using Lion.Engine;
using System.Numerics;

namespace LionArcade;

public sealed class BlockFall : TierTwoGame
{
	private const int W = 10, H = 20, Cell = 25;
	private static readonly (int X, int Y)[][] Shapes =
	[
		[(0,0),(1,0),(2,0),(3,0)], [(0,0),(0,1),(1,1),(2,1)], [(0,0),(1,0),(1,1),(2,1)],
		[(1,0),(1,1),(1,2),(0,1),(2,1)], [(0,0),(1,0),(0,1),(1,1)], [(0,0),(0,1),(1,1),(0,2),(1,2)],
		[(0,0),(1,0),(2,0),(0,1),(2,1)], [(0,0),(1,0),(2,0),(1,1)]
	];
	private static readonly Vector3[] Inks =
	[
		new(0.45f,0.93f,1), new(0.99f,0.57f,0.43f), new(0.71f,0.86f,0.4f), new(0.93f,0.54f,0.91f),
		new(0.99f,0.78f,0.39f), new(0.43f,0.66f,1), new(0.71f,0.8f,0.96f), new(0.49f,0.94f,0.65f)
	];
	private readonly int[] _board = new int[W * H];
	private readonly SpriteRenderer[] _tiles = new SpriteRenderer[W * H], _active = new SpriteRenderer[5], _ghost = new SpriteRenderer[5],
		_hold = new SpriteRenderer[5], _next = new SpriteRenderer[5];
	private readonly int[] _bag = new int[Shapes.Length];
	private readonly Random _random = new(12019);
	private int _bagCursor, _x, _y, _type, _nextType, _reserve = -1, _angle, _rows, _score, _locked, _rotations, _holds, _shift;
	private float _gravity, _repeat, _lockDelay;
	private bool _held;
	protected override string Title => "Block Fall";
	protected override string Subtitle => "GRAVITY FOUNDRY";
	protected override string Brief => "FORGE ROWS FROM EIGHT ASYMMETRIC SHAPES";
	protected override string Controls => "ARROWS SHIFT / DROP   X / Z ROTATE   C HOLD   SPACE SLAM";
	protected override string[] Modes => ["STANDARD / 18 ROWS", "SPRINT / 28 ROWS"];
	protected override Vector3 Accent => Inks[0];
	protected override Vector3 Secondary => Inks[4];
	private static Vector2 Board(int x, int y) => new((x - 4.5f) * Cell, (9.5f - y) * Cell);
	protected override void Build()
	{
		Rect("Foundry tray", 0, 0, W * Cell + 12, H * Cell + 12, Dim * 0.23f, 1);
		for (int i = 0; i < _tiles.Length; i++) _tiles[i] = Piece("Board tile", 2, Board(i % W, i / W), new(Cell - 1), Dim * 0.18f, 3);
		Label("Stored piece label", "HOLD   C", -314, 159, 18, Accent);
		Label("Preview label", "NEXT", 314, 159, 18, Secondary);
		Label("Drop guide", "X  ROTATE RIGHT\nZ  ROTATE LEFT\nSPACE  HARD DROP", 316, -98, 13, Dim);
		for (int i = 0; i < 5; i++)
		{
			_active[i] = Piece("Falling alloy", 2, Vector2.Zero, new(Cell - 1), Paper, 8);
			_ghost[i] = Piece("Projected alloy", 2, Vector2.Zero, new(Cell - 1), Dim, 5);
			_hold[i] = Piece("Stored alloy", 2, Vector2.Zero, new(22), Paper, 6);
			_next[i] = Piece("Queued alloy", 2, Vector2.Zero, new(22), Paper, 6);
		}
		_bagCursor = _bag.Length;
		_nextType = Pull();
		Spawn();
	}
	private int Pull()
	{
		if (_bagCursor == _bag.Length)
		{
			for (int i = 0; i < _bag.Length; i++) _bag[i] = i;
			_random.Shuffle(_bag.AsSpan());
			_bagCursor = 0;
		}
		return _bag[_bagCursor++];
	}
	private int Level => 1 + _rows / 5;
	private void Spawn()
	{
		_type = _nextType; _nextType = Pull();
		_held = false; PlaceNew();
	}
	private void PlaceNew()
	{
		_x = 3; _y = 0; _angle = 0; _lockDelay = _gravity = 0;
		if (!Fits(_x, _y, _angle)) { Finish("FOUNDRY FILLED"); return; }
		DrawAll(); Hud();
	}
	private static (int X, int Y) Turn((int X,int Y) p, int turn)
	{
		return turn switch { 1 => (2-p.Y,p.X), 2 => (2-p.X,2-p.Y), 3 => (p.Y,2-p.X), _ => p };
	}
	private bool Fits(int x, int y, int angle)
	{
		foreach (var raw in Shapes[_type])
		{
			var p = Turn(raw, angle);
			int px = x + p.X, py = y + p.Y;
			if ((uint)px >= W || py >= H || (py >= 0 && _board[py*W+px] != 0)) return false;
		}
		return true;
	}
	protected override void Simulate()
	{
		bool swap = Edge(67), rotate = Edge(88) | Edge(265), reverse = Edge(90), slam = Edge(32);
		Vector2 move = Drive();
		int side = Math.Sign(move.X);
		bool shift = side != 0 && (side != _shift || (_repeat -= Step) <= 0);
		if (shift)
		{
			if (Fits(_x + side, _y, _angle)) { _x += side; _lockDelay = 0; }
			_repeat = side != _shift ? 0.15f : 0.043f;
		}
		_shift = side;
		if (rotate || reverse)
		{
			int angle = (_angle + (reverse ? 3 : 1)) % 4;
			ReadOnlySpan<(int X,int Y)> kicks = [(0,0), (-1,0), (1,0), (0,-1), (-2,0), (2,0), (0,-2)];
			foreach (var kick in kicks)
			{
				if (!Fits(_x + kick.X, _y + kick.Y, angle)) continue;
				_x += kick.X; _y += kick.Y; _angle = angle; _rotations++; _lockDelay = 0;
				Sound("Tap", 0.36f); break;
			}
		}
		if (swap && !_held)
		{
			int old = _type;
			if (_reserve < 0) { _type = _nextType; _nextType = Pull(); } else _type = _reserve;
			_reserve = old; _held = true; _holds++;
			PlaceNew(); return;
		}
		if (slam)
		{
			int bottom = Bottom();
			_score += (bottom - _y) * 2; _y = bottom;
			Lock(); return;
		}
		_gravity += Step;
		if (_gravity >= (move.Y < 0 ? 0.049f : Math.Max(0.09f, 0.64f - Level * 0.06f - Mode * 0.12f)))
		{
			_gravity = 0;
			if (Fits(_x, _y + 1, _angle)) _y++;
		}
		if (Fits(_x, _y + 1, _angle)) _lockDelay = 0;
		else if ((_lockDelay += Step) >= 0.38f) { Lock(); return; }
		DrawPiece(_active, _type, _angle, Board(_x,_y), Cell, 1);
		DrawPiece(_ghost, _type, _angle, Board(_x,Bottom()), Cell, 0.28f);
	}
	private int Bottom()
	{
		int y = _y;
		while (Fits(_x, y + 1, _angle)) y++;
		return y;
	}
	private void Lock()
	{
		foreach (var raw in Shapes[_type])
		{
			var p = Turn(raw, _angle);
			int y = p.Y + _y;
			if (y < 0) { Finish("FOUNDRY FILLED"); return; }
			_board[y * W + p.X + _x] = _type + 1;
		}
		_locked++;
		int lines = 0;
		for (int y = H - 1; y >= 0; y--)
		{
			bool full = true;
			for (int x = 0; x < W; x++) if (_board[y * W + x] == 0) { full = false; break; }
			if (!full) continue;
			Array.Copy(_board, 0, _board, W, y * W);
			Array.Clear(_board, 0, W);
			lines++; y++;
		}
		_rows += lines; _score += 100 * lines * lines * Level;
		Sound(lines > 0 ? "Clear" : "Hit", 0.56f);
		if (_rows >= (Mode == 0 ? 18 : 28)) { DrawAll(); Hud(); Finish("QUOTA FORGED"); }
		else Spawn();
	}
	private void DrawAll()
	{
		for (int i = 0; i < _board.Length; i++) _tiles[i].SetColor(_board[i] == 0 ? Dim * 0.18f : Inks[_board[i]-1]);
		DrawPiece(_active, _type, _angle, Board(_x,_y), Cell, 1);
		DrawPiece(_ghost, _type, _angle, Board(_x,Bottom()), Cell, 0.28f);
		DrawPiece(_hold, _reserve, 0, new(-351,112), 23, 1);
		DrawPiece(_next, _nextType, 0, new(280,112), 23, 1);
	}
	private static void DrawPiece(SpriteRenderer[] pool, int type, int angle, Vector2 origin, float size, float tint)
	{
		for (int i = 0; i < pool.Length; i++)
		{
			if (type < 0 || i >= Shapes[type].Length) { pool[i].Entity.SetVisible(false); continue; }
			var p = Turn(Shapes[type][i],angle);
			Paint(pool[i], origin + new Vector2(p.X * size, -p.Y * size), Inks[type] * tint);
		}
	}
	private void Hud()
	{
		Status(0, $"HEAT {Level}  ROWS {_rows:00}"); Status(1, $"SCORE {_score:00000}"); Status(2, $"CASTS {_locked:00}");
	}
	protected override object Snapshot() => new { X = _x, Y = _y, Rotations = _rotations, Holds = _holds, Locked = _locked, Rows = _rows, Level };
}
