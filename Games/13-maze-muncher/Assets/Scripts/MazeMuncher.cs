using Lion.Engine;
using System.Numerics;

namespace LionArcade;

public sealed class MazeMuncher : TierTwoGame
{
	private const int W = 23, H = 15;
	private readonly bool[] _walk = new bool[W * H];
	private readonly SpriteRenderer?[] _dots = new SpriteRenderer?[W * H];
	private readonly byte[] _food = new byte[W * H];
	private readonly GridPathfinder _search = new(W, H);
	private readonly Entity[] _rivals = new Entity[4];
	private readonly int[] _cells = new int[4];
	private readonly int[] _nest = [W + 21, 13 * W + 21, 13 * W + 1, 7 * W + 11];
	private Entity _runner;
	private int _player, _dx = 1, _dy, _wantX = 1, _wantY, _maze, _lives, _left, _score, _gathered, _chases, _powers;
	private float _clock, _elapsed, _delay, _phase, _rush;
	private static readonly Vector3[] Rivals = [new(1,0.43f,0.62f),new(0.71f,0.60f,1),new(0.46f,0.94f,0.95f),new(1,0.66f,0.36f)];
	protected override string Title => "Maze Muncher";
	protected override string Subtitle => "LUMEN VAULT COURIER";
	protected override string Brief => "CLEAR THREE VAULTS / LIGHT UP THE PURSUERS";
	protected override string Controls => "WASD OR ARROWS STEER";
	protected override string[] Modes => ["COURIER / 4 HULLS","PURSUIT / 3 HULLS"];
	protected override Vector3 Accent => new(1,0.82f,0.45f);
	protected override Vector3 Secondary => new(0.57f,0.81f,1);
	private static Vector2 Point(int index) => new((index % W - 11) * 32, (7 - index / W) * 32);

	protected override void Build()
	{
		Rect("Vault foundation", 0, 0, W * 32 + 12, H * 32 + 12, Secondary * 0.19f);
		for(int y = 0; y < H; y++)
		for(int x = 0; x < W; x++)
		{
			int i = y*W+x;
			_walk[i] = x is > 0 and < W-1 && y is > 0 and < H-1 && (x % 2 == 1 || y % 2 == 1)
				&& !(y % 2 == 0 && x % 4 == 3 && y % 4 == 0);
			if (_walk[i])
				_dots[i] = Piece("Lumen bead", 0, Point(i), new(9), Paper, 6);
			else
				Piece("Vault lattice", 2, Point(i), new(31), Secondary * (0.36f + ((x+y)%3)*0.1f), 3);
		}
		_runner = Piece("Lumen collector", 1, Vector2.Zero, new(30), Accent, 12).Entity;
		for(int i = 0; i < 4; i++) _rivals[i] = Piece("Vault pursuer", 3, Vector2.Zero, new(29), Rivals[i], 11).Entity;
		_lives = Mode == 0 ? 4 : 3;
		BeginVault();
	}
	private void BeginVault()
	{
		_maze++; _left = 0;
		for(int i = 0; i < _food.Length; i++)
		{
			if (!_walk[i]) continue;
			bool bonus = (i == W + 4 || i == 13*W+18 || i == 13*W+1 || i == W+21);
			_food[i] = bonus ? (byte)2 : (byte)1;
			_dots[i]!.SetColor(bonus ? Accent : Paper * 0.7f);
			_dots[i]!.Entity.Transform.Scale = new(bonus ? 2.1f : 1);
			_dots[i]!.Entity.SetVisible(true);
			_left++;
		}
		ResetPositions();
		Hud();
	}
	private void ResetPositions()
	{
		_player = W + 1; _dx = _wantX = 1; _dy = _wantY = 0;
		_delay = 0.95f; _rush = 0; _phase = 0; _elapsed = 0;
		_runner.Transform.Position = Point(_player);
		for(int i = 0; i < 4; i++) { _cells[i] = _nest[i]; _rivals[i].Transform.Position = Point(_cells[i]); }
	}
	private int Move(int cell, int x, int y)
	{
		int col = cell % W + x, row = cell / W + y;
		if ((uint)col >= W || (uint)row >= H || !_walk[row * W + col]) return cell;
		return row * W + col;
	}
	protected override void Simulate()
	{
		Vector2 steer = Drive();
		if (steer.X != 0) { _wantX = Math.Sign(steer.X); _wantY = 0; }
		else if (steer.Y != 0) { _wantX = 0; _wantY = -Math.Sign(steer.Y); }
		if ((_delay -= Step) > 0) return;
		_elapsed += Step; _rush -= Step; _phase += Step;
		float interval = Math.Max(0.079f, 0.145f - _maze*0.013f - Mode*0.019f);
		if ((_clock += Step) < interval) return;
		_clock -= interval;
		int next = Move(_player,_wantX,_wantY);
		if (next != _player) { _dx = _wantX; _dy = _wantY; }
		else next = Move(_player,_dx,_dy);
		_player = next;
		_runner.Transform.Position = Point(_player);
		_runner.Transform.Rotation = _dx != 0 ? -90 * _dx : 90 + 90 * _dy;
		if (_food[next] != 0)
		{
			if (_food[next] == 2) { _rush = 5.4f; _powers++; Sound("Start",0.48f); }
			else if (_gathered % 4 == 0) Sound("Tap",0.19f);
			_food[next] = 0; _dots[next]!.Entity.SetVisible(false); _gathered++; _left--; _score += 10;
			if (_left == 0) { if (_maze == 3) Finish("VAULTS CLEARED"); else BeginVault(); return; }
		}
		// Move every other beat during overload, and alternate scatter and pursuit windows.
		bool scatter = _phase % 14 < 4;
		for (int i = 0; i < _cells.Length; i++)
		{
			if (_elapsed > 1.65f && (_rush <= 0 || (_gathered + (int)(_elapsed / interval)) % 2 == 0))
			{
				int ahead = _player;
				for(int n = 0; n < (i == 1 ? 4 : i == 2 ? 2 : 0); n++) ahead = Move(ahead,_dx,_dy);
				int target = scatter || _rush > 0 || i == 3 && Vector2.DistanceSquared(Point(_player),Point(_cells[i])) < 130*130 ? _nest[(i+1)%4] : ahead;
				int step = _search.NextStep(_walk,_cells[i],target);
				if (step >= 0) { _cells[i] = step; _chases++; }
			}
			_rivals[i].Transform.Position = Point(_cells[i]);
			_rivals[i].GetComponent<SpriteRenderer>()!.SetColor(_rush > 0 ? Secondary * 0.77f : Rivals[i]);
			if (_cells[i] != _player) continue;
			if (_rush > 0)
			{
				_cells[i] = _nest[i]; _score += 200; Sound("Break",0.55f);
			}
			else
			{
				_lives--; Sound("Miss"); Hud();
				if (_lives == 0) Finish("VAULT CLOSED"); else ResetPositions();
				return;
			}
		}
		Hud();
	}
	private void Hud()
	{
		Status(0,$"VAULT {_maze} / 3   HULL {_lives}"); Status(1,$"SCORE {_score:00000}"); Status(2,_rush > 0 ? "OVERLOAD" : $"LUMENS {_left:000}");
	}
	protected override object Snapshot() => new { Vault = _maze, Cell = _player, Lives = _lives, Gathered = _gathered, Powers = _powers, Chases = _chases };
}
