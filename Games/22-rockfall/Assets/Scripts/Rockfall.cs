using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class Rockfall : TierThreeGame
{
	private const int W = 31, H = 15, Air = 0, Dirt = 1, Boulder = 2, Gem = 3, Wall = 4, Gate = 5;
	private const int Start = 8 * W + 3, Exit = 8 * W + 28;
	private readonly byte[] _grid = new byte[W * H];
	private readonly bool[] _falling = new bool[W * H];
	private readonly SpriteRenderer[] _earth = new SpriteRenderer[W * H], _item = new SpriteRenderer[W * H];
	private Entity _miner;
	private int _cell, _stage, _collected, _ore, _falls, _cut, _lives, _crushed, _slides;
	private float _beat, _time;

	protected override string Title => "Rockfall";
	protected override string Subtitle => "AMETHYST PRESSURE SHAFT";
	protected override string Brief => "CUT DIRT / GATHER CRYSTALS / WATCH THE CEILING";
	protected override string Controls => "WASD OR ARROWS MINE   PUSH BOULDERS SIDEWAYS";
	protected override string[] Modes => ["SURVEY / 75 SECONDS", "PRESSURE / 48 SECONDS"];
	protected override Vector3 Accent => new(0.79f, 1, 0.52f);
	protected override Vector3 Secondary => new(0.77f, 0.57f, 0.97f);
	private static Vector2 Point(int cell) => new((cell % W - 15) * 35, (7 - cell / W) * 32);

	protected override void Build()
	{
		for (int i = 0; i < _grid.Length; i++)
		{
			_earth[i] = Rect("Shale cell", Point(i).X, Point(i).Y, 33, 30, Secondary * 0.28f, 3);
			_item[i] = Piece("Cave object", 2, Point(i), new(31, 28), Secondary, 8);
		}
		_miner = Piece("Pressure miner", 1, Point(Start), new(38, 35), Paper, 16).Entity;
		_lives = Mode == 0 ? 4 : 3;
		NewCave();
	}
	private void NewCave()
	{
		_stage++;
		_cell = Start;
		_collected = 0;
		_time = Mode == 0 ? 75 : 48;
		_ore = _stage + 6;
		var random = new Random(22083 + _stage * 97);
		Array.Clear(_falling);
		for (int i = 0; i < _grid.Length; i++)
		{
			int x = i % W, y = i / W;
			_grid[i] = (byte)(x == 0 || y == 0 || x == W - 1 || y == H - 1 ? Wall
				: y == 8 && x > 1 && x < 8 ? Air
				: random.Next(100) switch { < 8 => Air, < 17 => Boulder, < 24 => Gem, _ => Dirt });
		}
		_grid[Exit] = Gate;
		_grid[5 * W + 7] = Boulder; _grid[6 * W + 7] = Air; _grid[7 * W + 7] = Air;
		_grid[8 * W + 4] = Gem; _grid[9 * W + 4] = Dirt;
		_grid[8 * W + 5] = Dirt; _grid[8 * W + 6] = Dirt;
		for (int i = 0; i < _grid.Length; i++) Draw(i);
		UpdateHud();
	}
	private void Draw(int i)
	{
		byte tile = _grid[i];
		_earth[i].Entity.SetVisible(tile is Dirt or Wall or Gate);
		_earth[i].SetColor(tile switch
		{
			Dirt => (i % 3 == 0 ? new Vector3(0.35f, 0.21f, 0.38f) : new(0.28f, 0.16f, 0.32f)),
			Wall => new(0.34f, 0.40f, 0.47f),
			_ => _collected >= _ore ? Accent * 0.60f : Secondary * 0.42f
		});
		_item[i].Entity.SetVisible(tile is Gem or Boulder or Gate);
		_item[i].Texture = TextureAsset.FromPath(tile == Boulder ? "Art/Piece2.png" : "Art/Piece0.png");
		_item[i].SetRegion(Vector2.Zero, Vector2.One, tile == Boulder ? new(34, 31) : new(19, 22));
		_item[i].SetColor(tile switch { Boulder => Secondary * 0.84f, Gem => Accent, _ => Paper });
	}
	protected override void Simulate()
	{
		_time -= Step;
		if (_time <= 0) { Finish("OXYGEN DEPLETED"); return; }
		if ((_beat -= Step) > 0) return;
		_beat = Mode == 0 ? 0.126f : 0.101f;
		MoveMiner();
		if (!Playing) return;
		DropObjects();
		_miner.Transform.Position = Point(_cell);
		UpdateHud();
	}
	private void MoveMiner()
	{
		Vector2 direction = Drive();
		int change = direction.X == 0 ? -Math.Sign(direction.Y) * W : Math.Sign(direction.X);
		int target = _cell + change;
		if (change == 0 || _grid[target] == Wall) return;
		if (_grid[target] == Gate)
		{
			if (_collected >= _ore)
			{
				if (_stage == 4) Finish("SHAFT CLEARED");
				else { Sound("Clear"); NewCave(); }
			}
			return;
		}
		if (_grid[target] == Boulder)
		{
			if (Math.Abs(change) != 1 || _grid[target + change] != Air || _falling[target]) return;
			_grid[target + change] = Boulder;
			Draw(target + change);
			_slides++;
		}
		if (_grid[target] == Gem) { _collected++; Sound("Tap"); if (_collected == _ore) Draw(Exit); }
		if (_grid[target] == Dirt) { _cut++; Sound("Tap", 0.24f); }
		_grid[target] = Air;
		_falling[target] = false;
		_cell = target;
		Draw(target);
	}
	private void DropObjects()
	{
		for (int i = (H - 1) * W - 1; i >= W; i--)
		{
			byte tile = _grid[i];
			if (tile is not (Boulder or Gem)) continue;
			int below = i + W;
			if (below == _cell)
			{
				if (_falling[i] && tile == Boulder)
				{
					_crushed++; _lives--; _falling[i] = false; _cell = Start;
					Sound("Miss");
					if (_lives <= 0) { Finish("MINER LOST"); return; }
				}
				continue;
			}
			int target = _grid[below] == Air ? below : -1;
			if (_grid[below] is Boulder or Gem)
			{
				if (_grid[i - 1] == Air && _grid[below - 1] == Air && i - 1 != _cell && below - 1 != _cell) target = below - 1;
				else if (_grid[i + 1] == Air && _grid[below + 1] == Air && i + 1 != _cell && below + 1 != _cell) target = below + 1;
			}
			_falling[i] = false;
			if (target < 0) continue;
			_grid[target] = tile; _falling[target] = true;
			_grid[i] = Air; _falls++;
			Draw(i); Draw(target);
		}
	}
	private void UpdateHud()
	{
		Status(0, $"SHAFT {_stage} / 4   CREW {_lives}");
		Status(1, $"CRYSTALS {_collected:00} / {_ore:00}");
		Status(2, $"OXYGEN {(int)MathF.Ceiling(_time):00}   {(_collected >= _ore ? "OPEN" : "SEALED")}");
	}
	protected override object Snapshot() => new { Stage = _stage, Gems = _collected, Falls = _falls, Cut = _cut, Crushed = _crushed, Pushes = _slides };
}
