using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class Corridor : TierFourGame
{
	private const int W = 19, H = 15, Count = 150;
	private const byte Wall = 1, Gate = 2, Seal = 3;
	private const float Left = -563, Right = 563, Top = 254, Bottom = -247;
	private const float Fov = 0.78f;
	private readonly byte[] _map = new byte[W * H];
	private readonly float[] _depth = new float[Count];
	private readonly Drone[] _drones = new Drone[9];
	private readonly Item[] _packs = new Item[8];
	private readonly SpriteRenderer[] _chart = new SpriteRenderer[W * H];
	private SpriteColumns _columns = null!;
	private SpriteRenderer _scope = null!;
	private TextRenderer _notice = null!;
	private Entity _mapRoot, _flash;
	private Vector2 _position, _office;
	private float _angle, _gun, _hurt, _hint, _travel;
	private int _level, _hull, _cells, _cards, _opened, _shots, _hits, _picked, _rays;
	private bool _showMap;
	private readonly record struct WallHit(float Distance, float U, byte Material, bool Side, int Cell);
	private sealed class Drone(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Point;
		public int Hull;
		public float Clock;
	}
	private sealed class Item(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Point;
		public int Kind;
		public bool Active;
	}

	protected override string Title => "Corridor";
	protected override string Subtitle => "PENUMBRAL ARCHIVE LAB";
	protected override string Brief => "OPEN SECURITY DOORS / RECOVER PASSES / REACH THE EXIT";
	protected override string Controls => "WASD MOVE   ARROWS TURN   E OPEN   SPACE FIRE   TAB MAP";
	protected override string[] Modes => ["ARCHIVE SWEEP", "BLACKOUT ALERT"];
	protected override Vector3 Accent => new(0.66f, 0.95f, 0.87f);
	protected override Vector3 Secondary => new(1, 0.65f, 0.47f);

	protected override void Build()
	{
		Rect("Ceiling", 0, 128, 1126, 253, new(0.135f, 0.22f, 0.26f), 4);
		Rect("Floor", 0, -125, 1126, 253, new(0.20f, 0.23f, 0.26f), 4);
		for (int i = 0; i < 13; i++)
		{
			Rect("Ceiling gradient", 0, 6 + i * 19, 1126, 19, new Vector3(0.085f, 0.13f, 0.17f) * (1 + i * 0.043f), 5);
			Rect("Floor gradient", 0, -6 - i * 19, 1126, 19, new Vector3(0.10f, 0.13f, 0.15f) * (1 + i * 0.06f), 5);
		}
		_columns = new(World, TextureAsset.FromPath("Art/CorridorWall.png"), Count, Left, Right, 7);
		for (int i = 0; i < _drones.Length; i++)
			_drones[i] = new(Piece("Archive security drone", 3, Vector2.Zero, new(41), Secondary, 17));
		for (int i = 0; i < _packs.Length; i++)
			_packs[i] = new(Piece("Archive pickup", 0, Vector2.Zero, new(35), Accent, 15));
		_scope = Piece("Survey pulse emitter", 1, new(0, -226), new(142, 103), Accent, 38);
		Rect("Reticle horizontal", 0, 0, 17, 2, Paper, 41);
		Rect("Reticle vertical", 0, 0, 2, 17, Paper, 41);
		_flash = Piece("Pulse flash", 0, new(0, -164), new(35, 31), Secondary, 36).Entity;
		_notice = Label("Archive notice", "", 0, -268, 16, Accent);
		_mapRoot = World.CreateEntity("Scanner overlay");
		Rect("Chart backing", 386, 138, 272, 182, new(0.05f, 0.10f, 0.15f), 46).Entity.SetParent(_mapRoot, false);
		for (int i = 0; i < _chart.Length; i++)
		{
			_chart[i] = Rect("Archive chart cell", 282 + i % W * 11, 60 + i / W * 11, 10, 10, Accent * 0.33f, 47);
			_chart[i].Entity.SetParent(_mapRoot, false);
		}
		_mapRoot.SetEnabled(false);
		_hull = Mode == 0 ? 100 : 75;
		_cells = 21;
		EnterSector();
	}

	private void EnterSector()
	{
		_level++; _cards = 0;
		Array.Clear(_map);
		for (int y = 0; y < H; y++)
		for (int x = 0; x < W; x++)
		{
			int i = y * W + x;
			if (x == 0 || y == 0 || x == W - 1 || y == H - 1) _map[i] = Wall;
			else if ((x == 6 || x == 12) && y % 5 != 0) _map[i] = Wall;
			else if ((y == 4 || y == 9) && x % 6 is not (2 or 3)) _map[i] = Wall;
			else if (y > 5 && (x * 2 + y * 9 + _level * 7) % 19 == 0) _map[i] = Wall;
		}
		foreach (int x in new[] {6, 12}) _map[2 * W + x] = Gate;
		_map[12 * W + 16] = Seal;
		_map[11 * W + 16] = 0; _map[11 * W + 15] = 0;
		_position = new(2.43f, 2.5f); _angle = 0;
		_office = new(16.45f, 13.32f);
		Vector2[] positions = [new(9.4f,2.55f),new(14.4f,2.7f),new(4.4f,6.85f),new(8.5f,8.1f),new(15.5f,6.5f),new(16.2f,10.4f),new(8.4f,12.4f),new(3.3f,11.4f),new(14.4f,12.48f)];
		for (int i = 0; i < _drones.Length; i++)
		{
			_drones[i].Point = positions[i]; _drones[i].Hull = i < 5 + _level ? 2 + _level / 2 : 0;
			_drones[i].Clock = 0.5f + i * 0.18f;
			_map[Cell(positions[i])] = 0;
		}
		Vector2[] loot = [new(4.2f,2.49f),new(10.4f,2.45f),new(15.6f,11.5f),new(4.5f,5.6f),new(13.5f,7.3f),new(10.4f,11.5f),new(15.3f,2.58f),_office];
		for (int i = 0; i < _packs.Length; i++)
		{
			_packs[i].Point = loot[i]; _packs[i].Kind = i == 1 || i == 2 ? 1 : i == 7 ? 3 : i % 2 == 0 ? 0 : 2;
			_packs[i].Active = true; _map[Cell(loot[i])] = 0;
		}
		Notice($"ARCHIVE SECTOR {_level} ONLINE");
	}
	private static int Cell(Vector2 p) => (int)MathF.Floor(p.Y) * W + (int)MathF.Floor(p.X);
	private static byte Tile(int x, int y, byte[] map) => (uint)x < W && (uint)y < H ? map[y * W + x] : Wall;
	private bool Occupied(Vector2 p)
	{
		for (int dy = -1; dy <= 1; dy += 2)
		for (int dx = -1; dx <= 1; dx += 2)
			if (Tile((int)MathF.Floor(p.X + dx * 0.19f), (int)MathF.Floor(p.Y + dy * 0.19f), _map) != 0) return true;
		return false;
	}

	protected override void Simulate()
	{
		_gun -= Step; _hurt -= Step; _hint -= Step;
		float turn = (Key(262) ? 1 : 0) - (Key(263) ? 1 : 0);
		_angle = MathF.IEEERemainder(_angle + turn * 2.28f * Step, MathF.Tau);
		Vector2 forward = new(MathF.Cos(_angle), MathF.Sin(_angle)), cross = new(-forward.Y, forward.X);
		Vector2 move = Unit(forward * Axis(3, 2) + cross * Axis(0, 1)) * ((Key(340) ? 3.8f : 2.88f) * Step);
		Vector2 proposed = _position + new Vector2(move.X, 0);
		if (!Occupied(proposed)) { _position.X = proposed.X; _travel += Math.Abs(move.X); }
		proposed = _position + new Vector2(0, move.Y);
		if (!Occupied(proposed)) { _position.Y = proposed.Y; _travel += Math.Abs(move.Y); }
		if (Edge(69)) OpenDoor(forward);
		if (Edge(258)) { _showMap = !_showMap; _mapRoot.SetEnabled(_showMap); }
		if (Fire && _gun <= 0 && _cells > 0)
		{
			_cells--; _shots++; _gun = 0.26f;
			float maxDistance = Cast(_position, forward).Distance;
			Drone? target = null;
			foreach (var drone in _drones)
			{
				if (drone.Hull <= 0) continue;
				var relative = drone.Point - _position;
				float along = Vector2.Dot(relative, forward);
				if (along < 0 || along > maxDistance || Math.Abs(Vector2.Dot(relative, cross)) > 0.30f) continue;
				maxDistance = along; target = drone;
			}
			if (target is not null) { target.Hull--; _hits++; Sound(target.Hull == 0 ? "Break" : "Hit", 0.47f); }
			else Sound("Tap", 0.35f);
		}
		_flash.SetVisible(_gun > 0.19f);
		_scope.Entity.Transform.Position = new(MathF.Sin(_travel * 7.2f) * 10, -226 - (_gun > 0.19f ? 11 : 0));
		foreach (var drone in _drones)
		{
			if (drone.Hull <= 0) continue;
			var offset = _position - drone.Point;
			float distance = offset.Length();
			if (distance <= 0.03f || distance > 7 || Cast(drone.Point, offset / distance).Distance < distance - 0.22f) continue;
			if (distance > 0.95f)
			{
				var next = drone.Point + Unit(offset) * ((0.61f + _level * 0.16f) * Step);
				if (!Occupied(next)) drone.Point = next;
			}
			if ((drone.Clock -= Step) <= 0.0f && distance < 3.4f && _hurt <= 0)
			{
				drone.Clock = 1.2f - Mode * 0.12f; _hurt = 0.65f; _hull -= 8 + Mode * 3;
				Sound("Miss"); Notice("SUIT IMPACT");
				if (_hull <= 0) { Finish("ARCHIVE SIGNAL LOST"); return; }
			}
		}
		foreach (var pack in _packs)
		{
			if (!pack.Active || !Near(pack.Point, _position, 0.37f)) continue;
			if (pack.Kind == 3)
			{
				if (_cards < 2) { Notice("TWO ARCHIVE PASSES REQUIRED"); continue; }
				if (_level == 3) Finish("ARCHIVE RECOVERED"); else { Sound("Clear"); EnterSector(); }
				break;
			}
			pack.Active = false; _picked++;
			if (pack.Kind == 1) { _cards++; Notice("ARCHIVE PASS RECOVERED"); }
			else if (pack.Kind == 2) { _hull = Math.Min(100, _hull + 27); Notice("SUIT PATCH"); }
			else { _cells += 14; Notice("PULSE CELLS COLLECTED"); }
			Sound("Start", 0.41f);
		}
		DrawView(forward, cross);
		if (_showMap) DrawChart();
		if (_hint <= 0) _notice.Text = "";
		Status(0, $"BAY {_level}/3   SUIT {_hull:000}");
		Status(1, $"CELLS {_cells:00}   PASSES {_cards} / 2");
		Status(2, _hurt > 0.5f ? "SUIT IMPACT" : "PENUMBRAL LAB");
	}

	private void OpenDoor(Vector2 direction)
	{
		var door = Cast(_position, direction);
		if (door.Distance > 1.42f || door.Material is not (Gate or Seal)) { Notice("NO DOOR IN REACH"); return; }
		if (door.Material == Seal && _cards < 2) { Notice("TWO ARCHIVE PASSES REQUIRED"); return; }
		_map[door.Cell] = 0; _opened++; Notice("PRESSURE GATE OPEN"); Sound("Hit");
	}
	private WallHit Cast(Vector2 origin, Vector2 direction)
	{
		int x = (int)MathF.Floor(origin.X), y = (int)MathF.Floor(origin.Y);
		int sx = direction.X < 0 ? -1 : 1, sy = direction.Y < 0 ? -1 : 1;
		float dx = 1 / MathF.Max(0.000001f, Math.Abs(direction.X)), dy = 1 / MathF.Max(0.000001f, Math.Abs(direction.Y));
		float nextX = (sx > 0 ? x + 1 - origin.X : origin.X - x) * dx;
		float nextY = (sy > 0 ? y + 1 - origin.Y : origin.Y - y) * dy;
		for (int i = 0; i < W + H; i++)
		{
			bool side = nextY < nextX;
			float distance;
			if (side) { y += sy; distance = nextY; nextY += dy; }
			else { x += sx; distance = nextX; nextX += dx; }
			byte tile = Tile(x, y, _map);
			if (tile == 0) continue;
			float u = side ? origin.X + direction.X * distance : origin.Y + direction.Y * distance;
			return new(Math.Max(0.04f, distance), u - MathF.Floor(u), tile, side, y * W + x);
		}
		return new(24, 0, Wall, false, 0);
	}
	private void DrawView(Vector2 direction, Vector2 cross)
	{
		for (int i = 0; i < _columns.Count; i++)
		{
			float view = (2 * (i + 0.5f) / Count - 1) * Fov;
			var trace = Cast(_position, direction + cross * view);
			_depth[i] = trace.Distance;
			float half = Math.Min(251, 226 / trace.Distance);
			float shade = Math.Clamp(1.16f - trace.Distance * 0.092f, 0.24f, 1) * (trace.Side ? 0.72f : 1);
			Vector3 tint = (trace.Material == Wall ? new Vector3(0.54f, 0.89f, 0.88f) : Secondary) * shade;
			float texel = Math.Clamp(trace.U, 0, 0.985f);
			_columns.Set(i, Math.Max(Bottom, -half), Math.Min(Top, half), tint, texel, texel + 0.014f);
		}
		_rays += Count;
		foreach (var drone in _drones) Project(drone.Art, drone.Point, direction, cross, 112, Secondary, drone.Hull > 0);
		foreach (var item in _packs)
			Project(item.Art, item.Point, direction, cross, item.Kind == 3 ? 96 : 51, item.Kind == 1 ? Secondary : Accent, item.Active);
	}
	private void Project(SpriteRenderer sprite, Vector2 at, Vector2 direction, Vector2 cross, float size, Vector3 color, bool active)
	{
		Vector2 delta = at - _position;
		float z = Vector2.Dot(delta, direction);
		float plane = Vector2.Dot(delta, cross) / Math.Max(0.1f, z) / Fov;
		int column = (int)((plane + 1) * 0.5f * Count);
		bool visible = active && z > 0.13f && (uint)column < Count && z < _depth[column] + 0.13f;
		sprite.Entity.SetVisible(visible);
		if (!visible) return;
		float scale = Math.Clamp(size / z, 8, 178);
		sprite.SetRegion(Vector2.Zero, Vector2.One, new(scale));
		sprite.Entity.Transform.Position = new(plane * Right, Math.Max(Bottom + scale / 2, -185 / z + scale / 2));
		sprite.SetColor(color * Math.Clamp(1.2f - z * 0.11f, 0.33f, 1));
		sprite.Order = 16 + (int)Math.Clamp(13 - z, 0, 13);
	}
	private void DrawChart()
	{
		int tile = Cell(_position);
		for (int i = 0; i < _chart.Length; i++)
			_chart[i].SetColor(i == tile ? Paper : _map[i] == Wall ? Accent * 0.39f : _map[i] > 0 ? Secondary * 0.73f : Accent * 0.15f);
	}
	private void Notice(string text) { _hint = 1.89f; _notice.Text = text; }
	protected override object Snapshot() => new { Sector = _level, Distance = _travel, Doors = _opened, Pickups = _picked, Shots = _shots, Hits = _hits, Rays = _rays, X = _position.X, Map = _showMap };
}
