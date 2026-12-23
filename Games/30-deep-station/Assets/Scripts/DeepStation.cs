using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class DeepStation : TierThreeGame
{
	private const int Leap = 1, Pulse = 2, Thermal = 4;
	private static readonly string[] Rooms =
	[
		"RECOVERY LOCK", "CAPACITOR GALLERY", "RADIANT SWITCHYARD", "ORBITAL PUMP",
		"DEAD AIR SHAFT", "SALT CONDENSER", "FISSION VEIN", "RELAY SPINDLE",
		"LIFT ANTECHAMBER", "PHASE VAULT", "TRAVERSE NODE", "NIGHT CORE"
	];
	private static readonly int[,] Neighbors =
	{
		{1,-1,4,-1}, {2,0,5,-1}, {3,1,6,-1}, {-1,2,7,-1},
		{5,-1,8,0}, {6,4,9,1}, {7,5,10,2}, {-1,6,-1,3},
		{9,-1,-1,4}, {10,8,-1,5}, {11,9,-1,6}, {-1,10,-1,-1}
	};
	private static readonly Vector2[] Chart = [new(0,0),new(1,0),new(2,0),new(3,0),new(0,1),new(1,1),new(2,1),new(3,1),new(0,2),new(1,2),new(2,2),new(3,2)];
	private readonly SpriteRenderer[] _terrain = new SpriteRenderer[11], _map = new SpriteRenderer[12], _door = new SpriteRenderer[4];
	private readonly Drone[] _drones = new Drone[6];
	private readonly Beam[] _beams = new Beam[24];
	private readonly bool[] _cleared = new bool[12];
	private Ledge[] _floor = [];
	private SpriteRenderer _surveyor = null!, _upgrade = null!;
	private Entity _camera, _saveBeacon, _showMap;
	private TextRenderer _bayLabel = null!, _message = null!;
	private Vector2 _foot, _velocity, _slide, _upgradePosition;
	private float _shield, _gun, _transfer, _notice, _time, _facing = 1;
	private int _bay, _energy, _systems, _visited, _changed, _saves, _blocks, _blasts, _jumpCount, _kills, _restored;
	private bool _landed, _doubleReady, _mapOpen;
	private sealed class Drone(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Position;
		public float Home, Direction;
		public int Health;
	}
	private sealed class Beam(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Position, Speed;
		public float Life;
		public bool Friendly;
	}
	private sealed record Checkpoint(int Bay, int Systems, int Visited, bool[] Cleared);

	protected override string Title => "Deep Station";
	protected override string Subtitle => "PELAGIC ORBITAL REACTOR";
	protected override string Brief => "CHART THE STATION / RESTORE SYSTEMS / REACH THE CORE";
	protected override string Controls => "A / D MOVE   SPACE JUMP   X PULSE   W / S LIFTS   F SAVE   TAB MAP";
	protected override string[] Modes => ["NEW DESCENT", "RESUME CHECKPOINT"];
	protected override Vector3 Accent => new(0.49f, 0.96f, 0.90f);
	protected override Vector3 Secondary => new(1, 0.69f, 0.52f);

	protected override void Build()
	{
		_camera = AttachInterfaceToCamera();
		Rect("Station plating", 0, 0, 1131, 518, new(0.095f, 0.15f, 0.22f), 1);
		for (int i = 0; i < 14; i++)
		{
			float x = -522 + i * 80;
			Rect("Bulkhead rib", x, 0, 7, 492, Secondary * 0.26f, 2);
			Rect("Emergency light", x + 6, 201, 23, 5, Accent * 0.57f, 3);
		}
		for (int i = 0; i < _terrain.Length; i++) _terrain[i] = Piece("Catwalk plate", 2, Vector2.Zero, new(40), Accent, 6);
		Vector2[] doors = [new(553, -120), new(-553, -120), new(0, 232), new(0, -219)];
		for (int i = 0; i < 4; i++) _door[i] = Piece("Station transfer", 2, doors[i], i < 2 ? new(41, 134) : new(112, 31), Secondary, 7);
		for (int i = 0; i < _drones.Length; i++)
			_drones[i] = new(Piece(i == 5 ? "Core sentinel" : "Leak drone", 3, Vector2.Zero, i == 5 ? new(108, 94) : new(44), Secondary, 13));
		for (int i = 0; i < _beams.Length; i++)
		{
			var art = Rect("Reactor pulse", 0, 0, 21, 6, Accent, 16);
			art.Entity.SetVisible(false); _beams[i] = new(art);
		}
		_surveyor = Piece("Orbital surveyor", 1, Vector2.Zero, new(50, 55), Paper, 20);
		_upgrade = Piece("System capsule", 0, Vector2.Zero, new(34), Accent, 17);
		_saveBeacon = Piece("Recovery pedestal", 2, new(-99, -164), new(42, 67), Accent, 9).Entity;
		_bayLabel = Label("Station caption", "", 0, 273, 17, Accent);
		_bayLabel.Entity.SetParent(_camera, false);
		_message = Label("System notice", "", 0, -272, 14, Secondary);
		_message.Entity.SetParent(_camera, false);
		_showMap = World.CreateEntity("Station chart");
		_showMap.SetParent(_camera, false);
		Rect("Station map glass", 0, 120, 243, 174, new(0.07f, 0.12f, 0.18f), 36).Entity.SetParent(_showMap, false);
		for (int i = 0; i < _map.Length; i++)
		{
			Vector2 cell = Chart[i];
			_map[i] = Rect("Chart bay", (cell.X - 1.5f) * 52, 83 + cell.Y * 35, 42, 23, Secondary, 39);
			_map[i].Entity.SetParent(_showMap, false);
		}
		_showMap.SetEnabled(false);
		_energy = 8;
		var profile = Mode == 1 ? LoadProfile<Checkpoint>("DeepStation", "checkpoint.json") : null;
		if (profile is { Bay: >= 0 and < 12, Cleared.Length: 12 })
		{
			_bay = profile.Bay; _systems = profile.Systems & 7; _visited = profile.Visited & 4095;
			profile.Cleared.CopyTo(_cleared, 0); _restored++;
		}
		Enter(_bay, new(-383, -198), Vector2.Zero);
	}

	private void Enter(int bay, Vector2 foot, Vector2 slide)
	{
		_bay = bay; _foot = foot; _slide = slide; _velocity = Vector2.Zero;
		_transfer = 0.56f; _shield = 0.75f; _time = 0; _changed++;
		_visited |= 1 << bay;
		_bayLabel.Text = Rooms[bay];
		_floor =
		[
			new(-566, 566, -198), new(-489, -235, -58 + bay % 3 * 17),
			new(-182, 183, 42), new(235, 506, -58 + bay % 4 * 14),
			new(-219, 214, 166)
		];
		for (int i = 0; i < _terrain.Length; i++)
		{
			_terrain[i].Entity.SetVisible(i < _floor.Length);
			if (i >= _floor.Length) continue;
			var band = _floor[i];
			_terrain[i].Entity.Transform.Position = new((band.Left + band.Right) / 2, band.Top - 12);
			_terrain[i].SetRegion(Vector2.Zero, Vector2.One, new(band.Right - band.Left, i == 0 ? 32 : 19));
			_terrain[i].SetColor((bay is 2 or 6 ? Secondary : Accent) * (0.45f + (i % 3) * 0.11f));
		}
		for (int i = 0; i < _door.Length; i++)
		{
			int target = Neighbors[bay, i];
			_door[i].Entity.SetVisible(target >= 0);
			_door[i].SetColor(target < 0 || Locked(target) ? Secondary * 0.51f : Accent * 0.68f);
		}
		for (int i = 0; i < _drones.Length; i++)
		{
			var drone = _drones[i];
			drone.Health = !_cleared[bay] && (bay == 11 || i < 2 + bay % 3) && bay != 0
				? i == 5 ? 23 : 1 + bay / 4 : 0;
			drone.Home = (i % 3 - 1) * 159 + 176;
			drone.Direction = -1; drone.Position = new(drone.Home, i % 2 == 0 ? -154 : 68);
			Paint(drone.Art, drone.Position, i == 5 ? Secondary : Accent * 0.79f, drone.Health > 0);
		}
		foreach (var beam in _beams) { beam.Life = 0; beam.Art.Entity.SetVisible(false); }
		_saveBeacon.SetVisible(IsSaveRoom);
		_upgradePosition = new(bay == 0 ? -199 : 167, bay == 4 ? -169 : -173);
		Paint(_upgrade, _upgradePosition, Accent, Ability != 0 && (_systems & Ability) == 0);
	}
	private bool IsSaveRoom => _bay is 0 or 5 or 10;
	private int Ability => _bay switch { 0 => Leap, 1 => Pulse, 4 => Thermal, _ => 0 };
	private bool Locked(int room) => room switch
	{
		2 => (_systems & Thermal) == 0, 5 => (_systems & Leap) == 0, 9 => (_systems & Pulse) == 0,
		11 => _systems != 7, _ => false
	};
	protected override void Simulate()
	{
		_time += Step; _shield -= Step; _gun -= Step; _transfer -= Step; _notice -= Step;
		_slide = Vector2.Lerp(_slide, Vector2.Zero, Step * 11.5f);
		_camera.Transform.Position = _slide;
		Vector2 motion = Drive();
		_velocity.X = MoveTowards(_velocity.X, motion.X * 297, 1260 * Step);
		if (motion.X != 0) _facing = Math.Sign(motion.X);
		if (Edge(32) && (_landed || _doubleReady))
		{
			if (!_landed) _doubleReady = false;
			_velocity.Y = (_systems & Leap) != 0 ? 550 : 468;
			_landed = false; _jumpCount++; Sound("Tap", 0.34f);
		}
		Vector2 before = _foot;
		_velocity.Y -= Step * 1090; _foot += _velocity * Step; _landed = false;
		foreach (var floor in _floor)
		{
			if (!floor.Land(before, _foot, out var landing)) continue;
			_foot.Y = landing.Y; _velocity.Y = 0; _landed = true; _doubleReady = (_systems & Leap) != 0;
		}
		TryExit(motion);
		_foot = Vector2.Clamp(_foot, new(-554, -198), new(554, 245));
		Vector2 body = _foot + new Vector2(0, 25);
		_surveyor.Entity.Transform.Position = body; _surveyor.FlipX = _facing < 0;
		if (Ability != 0 && (_systems & Ability) == 0 && Near(body, _upgradePosition, 42))
		{
			_systems |= Ability;
			_upgrade.Entity.SetVisible(false); Sound("Clear");
			Notice(Ability == Leap ? "LEAP COIL  DOUBLE JUMP" : Ability == Pulse ? "ION PULSE  X FIRE" : "THERMAL LINER  RADIANT BAY UNSEALED");
		}
		if (Key(88) && _gun <= 0 && (_systems & Pulse) != 0)
		{
			_gun = 0.21f; _blasts++; FireBeam(body + new Vector2(_facing * 29, 0), new(_facing * 720, 0), true);
		}
		foreach (var drone in _drones)
		{
			if (drone.Health <= 0) continue;
			drone.Position.X += drone.Direction * (54 + _bay * 4) * Step;
			if (MathF.Abs(drone.Position.X - drone.Home) > (drone == _drones[^1] ? 96 : 59)) drone.Direction *= -1;
			drone.Art.Entity.Transform.Position = drone.Position;
			if (Near(body, drone.Position, 37)) Hurt();
		}
		if (_bay == 11 && _drones[^1].Health > 0 && _time > 1.15f)
		{
			_time = 0;
			for (int i = -1; i < 2; i++) FireBeam(_drones[^1].Position, new(-390, i * 126), false);
		}
		foreach (var beam in _beams) UpdateBeam(beam, body);
		if (_drones.All(drone => drone.Health <= 0))
		{
			_cleared[_bay] = true;
			if (_bay == 11) { WriteSave(); Finish("ORBITAL CORE RECOVERED"); }
		}
		if (Edge(70))
		{
			if (IsSaveRoom) { _energy = 8; WriteSave(); }
			else Notice("RECOVERY BEACON REQUIRED");
		}
		if (Edge(258)) { _mapOpen = !_mapOpen; _showMap.SetEnabled(_mapOpen); }
		if (_mapOpen)
			for (int i = 0; i < _map.Length; i++)
				_map[i].SetColor(i == _bay ? Accent : (_visited & (1 << i)) != 0 ? Secondary * 0.80f : Secondary * 0.24f);
		if (_notice <= 0) _message.Text = "";
		Status(0, $"ENERGY {_energy} / 8");
		Status(1, $"SYSTEMS {System.Numerics.BitOperations.PopCount((uint)_systems)} / 3");
		Status(2, IsSaveRoom ? "RECOVERY  F SAVE" : $"BAYS {System.Numerics.BitOperations.PopCount((uint)_visited):00} / 12");
	}
	private void TryExit(Vector2 motion)
	{
		if (_transfer > 0) return;
		int direction = _foot.X > 537 ? 0 : _foot.X < -537 ? 1
			: MathF.Abs(_foot.X) < 59 && motion.Y > 0 && _foot.Y > 153 ? 2
			: MathF.Abs(_foot.X) < 59 && motion.Y < 0 && _foot.Y < -171 ? 3 : -1;
		if (direction < 0) return;
		int target = Neighbors[_bay, direction];
		if (target < 0 || Locked(target))
		{
			_foot.X = Math.Clamp(_foot.X, -523, 523); _transfer = 0.46f;
			if (target >= 0) { _blocks++; Notice("TRANSFER SEALED  SYSTEM REQUIRED"); }
			return;
		}
		Vector2 foot = direction switch { 0 => new(-503, -198), 1 => new(503, -198), 2 => new(0, -191), _ => new(0, 161) };
		Vector2 slide = direction switch { 0 => new(-385, 0), 1 => new(385, 0), 2 => new(0, -225), _ => new(0, 225) };
		Enter(target, foot, slide); Sound("Start", 0.45f);
	}
	private void FireBeam(Vector2 start, Vector2 speed, bool friendly)
	{
		foreach (var beam in _beams)
		{
			if (beam.Life > 0) continue;
			beam.Life = 1.35f; beam.Position = start; beam.Speed = speed; beam.Friendly = friendly;
			beam.Art.SetColor(friendly ? Accent : Secondary); beam.Art.Entity.SetVisible(true); Sound("Tap", 0.28f); return;
		}
	}
	private void UpdateBeam(Beam beam, Vector2 body)
	{
		if (beam.Life <= 0) return;
		beam.Life -= Step; beam.Position += beam.Speed * Step;
		if (beam.Friendly)
		{
			foreach (var drone in _drones)
			{
				if (drone.Health <= 0 || !Near(beam.Position, drone.Position, drone == _drones[^1] ? 61 : 27)) continue;
				drone.Health--; beam.Life = 0; Sound("Hit", 0.35f);
				if (drone.Health == 0) { _kills++; drone.Art.Entity.SetVisible(false); Sound("Break"); }
				break;
			}
		}
		else if (Near(body, beam.Position, 26)) { Hurt(); beam.Life = 0; }
		beam.Art.Entity.Transform.Position = beam.Position;
		beam.Art.Entity.SetVisible(beam.Life > 0);
	}
	private void Hurt()
	{
		if (_shield > 0) return;
		_shield = 1.3f; _energy--; Sound("Miss");
		if (_energy == 0) Finish("SUIT SIGNAL LOST");
	}
	private void WriteSave()
	{
		if (SaveProfile("DeepStation", "checkpoint.json", new Checkpoint(_bay, _systems, _visited, _cleared))) { _saves++; Notice("RECOVERY CHECKPOINT SAVED"); }
		else Notice("SAVE FAILED   F RETRY");
	}
	private void Notice(string text) { _notice = 2.4f; _message.Text = text; }
	protected override object Snapshot() => new { Bay = _bay, Changes = _changed, Systems = _systems, Visited = _visited, Jumps = _jumpCount, Blocks = _blocks, Shots = _blasts, Saves = _saves, Restored = _restored, MapOpen = _mapOpen, Kills = _kills };
}
