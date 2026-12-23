using Lion.Engine;
using System.Numerics;

namespace LionArcade;

public sealed class GardenCrawler : TierTwoGame
{
	private const int W = 25, H = 14, FungusLayer = 10;
	private readonly SpriteRenderer[] _fungi = new SpriteRenderer[W * H];
	private readonly byte[] _health = new byte[W * H];
	private readonly Dictionary<Entity, int> _cells = [];
	private readonly List<Segment> _train = new(22);
	private readonly List<Entity> _bolts = new(12);
	private Entity _keeper, _spider, _flea;
	private float _clock, _fire, _time, _safe, _x, _y;
	private int _wave, _lives, _points, _splits, _broken, _shots;
	private sealed class Segment(Entity sprite, int col, int row, bool head)
	{
		internal readonly Entity Sprite = sprite;
		internal int Col = col, Row = row, Direction = 1;
		internal bool Head = head;
	}
	protected override string Title => "Garden Crawler";
	protected override string Subtitle => "GLOWCAP NIGHT GARDEN";
	protected override string Brief => "PROTECT THE GROW BEDS / BREAK THE CHAINS";
	protected override string Controls => "WASD MOVE   SPACE PRUNE";
	protected override string[] Modes => ["NIGHT GARDEN", "WILD GROWTH"];
	protected override Vector3 Accent => new(0.72f, 0.95f, 0.43f);
	protected override Vector3 Secondary => new(1, 0.57f, 0.47f);
	private static Vector2 Cell(int x, int y) => new((x - 12) * 42, 218 - y * 30);
	protected override void Build()
	{
		Rect("Greenhouse rail", 0, -211, 1050, 2, Accent * 0.43f);
		for (int y = 0; y < H; y++)
		for (int x = 0; x < W; x++)
		{
			int i = y * W + x;
			var mushroom = Piece("Glowcap", 2, Cell(x, y), new(24, 24), Accent, 3);
			Box(mushroom.Entity, new(20, 20), BodyType.Static, layer: FungusLayer, mask: 0);
			_fungi[i] = mushroom;
			_cells.Add(mushroom.Entity, i);
			if (y > 1 && (x * 23 + y * 29 + x * y * 3) % 17 < 11) Plant(i);
			else mushroom.Entity.SetEnabled(false);
		}
		_keeper = Piece("Pruning skiff", 1, new(0, -247), new(44, 37), Paper, 15).Entity;
		_spider = Piece("Skimmer", 3, new(-520, -206), new(43, 27), Secondary, 13).Entity;
		_flea = Piece("Spore carrier", 0, new(520, 232), new(19), Secondary, 11).Entity;
		_lives = Mode == 0 ? 5 : 3;
		_y = -247;
		BeginBed();
	}
	private void Plant(int index)
	{
		_health[index] = 2;
		_fungi[index].Entity.SetEnabled(true);
		_fungi[index].SetColor(Accent * 0.62f);
	}
	private void BeginBed()
	{
		_wave++;
		_time = 0;
		for (int i = 0; i < 8 + _wave * 2; i++)
		{
			int col = 15 - i;
			var art = Piece("Crawler joint", i == 0 ? 3 : 0, Cell(col, 0), new(35, 29), i == 0 ? Secondary : Paper, 12);
			_train.Add(new(art.Entity, col, 0, i == 0));
		}
		Hud();
	}
	protected override void Simulate()
	{
		_time += Step; _safe -= Step; _fire -= Step; _clock += Step;
		Vector2 move = Unit(Drive());
		_x = Math.Clamp(_x + move.X * 410 * Step, -520, 520);
		_y = Math.Clamp(_y + move.Y * 330 * Step, -257, -189);
		_keeper.Transform.Position = new(_x, _y);
		_spider.Transform.Position = new(Wrap(-520 + _time * (188 + Mode * 55), 544), -194 + MathF.Sin(_time * 4) * 42);
		float fleaY = 242 - _time % 6.2f * 83;
		int fleaX = (int)(_time / 6.2f) * 7 % W;
		_flea.Transform.Position = new(Cell(fleaX, 0).X, fleaY);
		int row = (int)((218 - fleaY) / 30);
		if (row is >= 2 and < H && ((row + fleaX) % 4 == 0) && _health[row * W + fleaX] == 0) Plant(row * W + fleaX);
		if (_clock >= Math.Max(0.071, 0.21 - _wave * 0.026 - Mode * 0.026))
		{
			_clock = 0;
			for (int i = _train.Count - 1; i >= 0; i--)
			{
				var part = _train[i];
				if (part.Head)
				{
					int next = part.Col + part.Direction;
					if ((uint)next >= W || _health[part.Row * W + next] != 0)
					{
						part.Direction *= -1;
						part.Row = part.Row == H - 1 ? 5 : part.Row + 1;
					}
					else part.Col = next;
				}
				else { part.Col = _train[i - 1].Col; part.Row = _train[i - 1].Row; }
				part.Sprite.Transform.Position = Cell(part.Col, part.Row);
			}
		}
		if (Fire && _fire <= 0)
		{
			_bolts.Add(Rect("Pruner pulse", _x, _y + 21, 4, 19, Paper, 16).Entity);
			_shots++; _fire = 0.16f;
			Sound("Tap", 0.32f);
		}
		for (int i = _bolts.Count - 1; i >= 0; i--)
		{
			Entity pulse = _bolts[i];
			Vector2 p = pulse.Transform.Position;
			Vector2 travel = new(0, 930 * Step);
			bool hit = World.CastBox(p, new(4, 13), 0, travel, out var impact, layers: 1u << FungusLayer);
			if (hit && _cells.TryGetValue(impact.Entity, out int index) && _health[index] > 0)
			{
				if (--_health[index] == 0) { impact.Entity.SetEnabled(false); _broken++; _points += 15; }
				else _fungi[index].SetColor(Secondary * 0.72f);
				Sound("Hit", 0.4f);
			}
			if (!hit)
			{
				int segment = _train.FindIndex(part => Vector2.DistanceSquared(part.Sprite.Transform.Position, p + travel) < 24 * 24);
				if (segment >= 0)
				{
					var part = _train[segment];
					if (segment + 1 < _train.Count && !_train[segment + 1].Head)
					{
						_train[segment + 1].Head = true;
						_splits++;
					}
					part.Sprite.Destroy();
					_train.RemoveAt(segment);
					_points += 100; hit = true; Sound("Break", 0.52f);
				}
			}
			if (hit || p.Y > 251) { pulse.Destroy(); _bolts.RemoveAt(i); Hud(); }
			else pulse.Transform.Position = p + travel;
		}
		if (_safe <= 0 && (Vector2.DistanceSquared(_spider.Transform.Position, new(_x, _y)) < 34 * 34 ||
			_train.Exists(part => Vector2.DistanceSquared(part.Sprite.Transform.Position, new(_x, _y)) < 29 * 29)))
		{
			_safe = 1.35f; _lives--; Sound("Miss");
			Hud();
			if (_lives == 0) { Finish("GARDEN OVERRUN"); return; }
		}
		if (_train.Count != 0) return;
		if (_wave == 3) Finish("GARDEN RESTORED");
		else { BeginBed(); Sound("Clear"); }
	}
	private void Hud()
	{
		Status(0, $"BED {_wave} / 3  HULL {_lives}");
		Status(1, $"SCORE {_points:00000}");
		Status(2, $"CRAWLERS {_train.Count:00}");
	}
	protected override object Snapshot() => new { Wave = _wave, Lives = _lives, Broken = _broken, Splits = _splits, Shots = _shots, Remaining = _train.Count, X = _x, Y = _y };
}
