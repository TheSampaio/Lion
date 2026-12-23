using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class PipePlumber : TierThreeGame
{
	private const int Columns = 94, Rows = 14, TerrainLayer = 17;
	private static readonly Vector2 Origin = new(-583, -311);
	private static readonly Vector2 TileSize = new(35);
	private static readonly Vector2 PlayerSize = new(27, 40);
	private readonly bool[] _tiles = new bool[Columns * Rows];
	private readonly List<Entity> _scenery = [];
	private readonly Pest[] _pests = new Pest[15];
	private readonly Entity[] _valves = new Entity[3];
	private readonly Vector2[] _valveAt = new Vector2[3];
	private readonly bool[] _collected = new bool[3];
	private Entity[] _shapes = [];
	private SpriteRenderer _technician = null!;
	private Entity _camera, _tower, _indicator;
	private Vector2 _position, _velocity;
	private float _jumpBuffer, _coyote, _safe;
	private int _course, _crew, _pressure, _jumps, _stomps, _boosts, _contacts, _deliveries;
	private bool _grounded;
	private sealed class Pest(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Position;
		public float Home, Direction;
		public bool Active;
	}
	protected override string Title => "Pipe Plumber";
	protected override string Subtitle => "VERDANT PRESSURE WORKS";
	protected override string Brief => "RESTORE THREE WATER LINES / STOMP THE RUST MITES";
	protected override string Controls => "A / D RUN   SPACE JUMP   HOLD SHIFT SPRINT";
	protected override string[] Modes => ["MAINTENANCE / 6 CREW", "NIGHT SHIFT / 4 CREW"];
	protected override Vector3 Accent => new(1, 0.84f, 0.47f);
	protected override Vector3 Secondary => new(0.51f, 0.95f, 0.74f);
	private static Vector2 Center(int x, int y) => Origin + new Vector2(x + 0.5f, y + 0.5f) * TileSize;

	protected override void Build()
	{
		_camera = AttachInterfaceToCamera();
		_technician = Piece("Pressure technician", 1, Vector2.Zero, new(45, 52), Paper, 20);
		_tower = Piece("Water relay crown", 2, new(2520, -108), new(75, 136), Secondary, 8).Entity;
		_indicator = Rect("Relay flag", 2538, -52, 54, 12, Accent, 13).Entity;
		for (int i = 0; i < _valves.Length; i++) _valves[i] = Piece("Regulator spool", 0, Vector2.Zero, new(29), Accent, 12).Entity;
		for (int i = 0; i < _pests.Length; i++)
			_pests[i] = new(Piece("Rust mite", 3, Vector2.Zero, new(35, 34), new(1, 0.57f, 0.50f), 13));
		_crew = Mode == 0 ? 6 : 4;
		NextCourse();
	}
	private void NextCourse()
	{
		_course++;
		foreach (var shape in _shapes) shape.Destroy();
		foreach (var entity in _scenery) entity.Destroy();
		_scenery.Clear();
		Array.Clear(_tiles);
		for (int x = 0; x < Columns; x++)
		{
			bool trench = x is >= 28 and <= 30 or >= 52 and <= 54 or >= 71 and <= 73;
			if (trench) continue;
			for (int y = 0; y < 3; y++) _tiles[y * Columns + x] = true;
		}
		AddPlatform(19, 5, 7); AddPlatform(27, 7, 5); AddPlatform(31, 5, 7);
		AddPlatform(45 + _course, 5, 5); AddPlatform(53, 6, 5); AddPlatform(60, 7, 4);
		AddPlatform(69, 5, 5); AddPlatform(74, 7, 4); AddPlatform(83, 5 + _course % 2, 6);
		for (int y = 3; y < 3 + _course; y++) { _tiles[y * Columns + 38] = true; _tiles[y * Columns + 39] = true; }
		_shapes = SolidTilemap.CreateColliders(World, _tiles, Columns, Rows, Origin, TileSize, TerrainLayer, 0);
		foreach (var region in SolidTilemap.Merge(_tiles, Columns, Rows))
		{
			var point = region.Center(Origin, TileSize);
			var size = region.Size(TileSize);
			var tile = Rect("Terracotta foundation", point.X, point.Y, size.X, size.Y, new(0.23f, 0.37f, 0.42f), 4);
			_scenery.Add(tile.Entity);
			for (int x = region.X; x < region.X + region.Width; x++)
			{
				Vector2 lip = Center(x, region.Y + region.Height - 1);
				_scenery.Add(Piece("Glazed top tile", 2, lip, new(34, 35), Secondary * (0.50f + (x % 4) * 0.09f), 5).Entity);
			}
		}
		for (int i = 0; i < 19; i++)
		{
			float x = i * 155 - 509, height = 21 + i % 4 * 19;
			_scenery.Add(Rect("Pressure riser", x, -197 + height / 2, 22, height, Secondary * 0.26f, 1).Entity);
			_scenery.Add(Rect("Pressure elbow", x + 10, -197 + height, 44, 9, Secondary * 0.36f, 2).Entity);
		}
		_valveAt[0] = new(-226, -177); _valveAt[1] = Center(35, 6); _valveAt[2] = Center(83, 8);
		Array.Clear(_collected);
		for (int i = 0; i < _valves.Length; i++) { _valves[i].Transform.Position = _valveAt[i]; _valves[i].SetVisible(true); }
		for (int i = 0; i < _pests.Length; i++)
		{
			var pest = _pests[i];
			pest.Home = i == 0 ? -52 : 4 + i * 162;
			int column = (int)((pest.Home - Origin.X) / TileSize.X);
			while (column + 2 < Columns && !_tiles[2 * Columns + column]) column++;
			pest.Home = Center(column, 3).X;
			pest.Position = new(pest.Home, -190); pest.Direction = -1; pest.Active = true;
			pest.Art.Entity.Transform.Position = pest.Position; pest.Art.Entity.SetVisible(true);
		}
		SpawnWorker();
	}
	private void AddPlatform(int x, int y, int length)
	{
		for (int i = x; i < x + length; i++) _tiles[y * Columns + i] = true;
	}
	private void SpawnWorker()
	{
		_position = new(-395, -183); _velocity = Vector2.Zero; _safe = 1.3f;
		_grounded = false;
	}
	protected override void Simulate()
	{
		_safe -= Step;
		float steer = Drive().X;
		float limit = Key(340) ? 370 : 291;
		_velocity.X = MoveTowards(_velocity.X, steer * limit, (_grounded ? 1410 : 760) * Step);
		if (steer != 0) _technician.FlipX = steer < 0;
		_jumpBuffer -= Step;
		_coyote = _grounded ? 0.10f : _coyote - Step;
		if (Edge(32)) _jumpBuffer = 0.14f;
		if (_jumpBuffer > 0 && _coyote > 0)
		{
			_velocity.Y = 549; _jumpBuffer = _coyote = 0; _grounded = false; _jumps++; Sound("Tap");
		}
		if (!Fire && _velocity.Y > 155) _velocity.Y -= 880 * Step;
		_velocity.Y = Math.Max(-824, _velocity.Y - 1140 * Step);
		float oldBottom = _position.Y - PlayerSize.Y / 2;
		MoveAxis(new(_velocity.X * Step, 0));
		_grounded = false;
		MoveAxis(new(0, _velocity.Y * Step));
		if (_position.Y < -395) { _safe = 0; _pressure = 0; Hurt(); }
		for (int i = 0; i < _pests.Length; i++)
		{
			var pest = _pests[i]; if (!pest.Active) continue;
			pest.Position.X += pest.Direction * (57 + _course * 14) * Step;
			if (MathF.Abs(pest.Position.X - pest.Home) > 41) pest.Direction *= -1;
			pest.Art.Entity.Transform.Position = pest.Position;
			if (!Near(_position, pest.Position, 36)) continue;
			if (oldBottom > pest.Position.Y + 3 && _velocity.Y <= 0)
			{
				pest.Active = false; pest.Art.Entity.SetVisible(false); _velocity.Y = 346; _stomps++; Sound("Break");
			}
			else Hurt();
		}
		for (int i = 0; i < _valves.Length; i++)
		{
			if (_collected[i] || !Near(_position, _valveAt[i], 39)) continue;
			_collected[i] = true; _boosts++; _pressure = 1; _valves[i].SetVisible(false); Sound("Start");
		}
		_technician.Entity.Transform.Position = _position;
		_technician.SetColor(_pressure > 0 ? Accent : Paper);
		_camera.Transform.Position = new(Math.Clamp(_position.X + 243, 0, 2310), 0);
		_indicator.Transform.Position = new(2541, -82 + 20 * _collected.Count(value => value));
		if (_position.X > 2511 && _position.Y < 170)
		{
			_deliveries++;
			if (_course == 3) Finish("WATER LINES RESTORED");
			else { Sound("Clear"); NextCourse(); }
		}
		Status(0, $"LINE {_course} / 3   CREW {_crew}");
		Status(1, $"STOMPS {_stomps:00}   SPOOLS {_boosts:00}");
		Status(2, _pressure > 0 ? "PRESSURE SHIELD" : "RUN TO THE TOWER");
	}
	private void MoveAxis(Vector2 delta)
	{
		if (delta == Vector2.Zero) return;
		// Keep the lateral sweep off the floor's contact skin. For ascent, preserve the head edge.
		Vector2 center = _position + (delta.Y > 0 ? new Vector2(0, 4) : Vector2.Zero);
		Vector2 size = delta.Y < 0 ? PlayerSize : PlayerSize - new Vector2(0, 8);
		if (!World.CastBox(center, size, 0, delta, out var hit, layers: 1u << TerrainLayer)) { _position += delta; return; }
		_position += delta * Math.Max(0, hit.Fraction - 0.015f);
		_contacts++;
		if (delta.X != 0) _velocity.X = 0;
		else { _grounded = delta.Y < 0; _velocity.Y = 0; }
	}
	private void Hurt()
	{
		if (_safe > 0) return;
		_safe = 1.4f;
		if (_pressure > 0) { _pressure = 0; Sound("Break"); return; }
		_crew--; Sound("Miss");
		if (_crew <= 0) Finish("PRESSURE LINE LOST");
		else SpawnWorker();
	}
	protected override object Snapshot() => new { Course = _course, X = _position.X, Y = _position.Y, Speed = _velocity.X, Jumps = _jumps, Stomps = _stomps, Boosts = _boosts, Contacts = _contacts, Colliders = _shapes.Length, Deliveries = _deliveries };
}
