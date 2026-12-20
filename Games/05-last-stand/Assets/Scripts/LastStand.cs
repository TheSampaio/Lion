using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class LastStand : ArcadeGame
{
	private const int Columns = 11, Rows = 5, DroneCount = Columns * Rows, FinalWave = 3;
	private const int DroneLayer = 0, ShieldLayer = 1, PilotLayer = 2, CourierLayer = 3;
	private const uint Drones = 1u << DroneLayer, Shields = 1u << ShieldLayer, Pilot = 1u << PilotLayer, Courier = 1u << CourierLayer;
	private const float LeftEdge = -548, RightEdge = 548, PilotY = -224, DefenseLine = -199;
	private const float CombatStep = 1f / 60;
	private static readonly Vector3[] Rank = [new(0.34f, 0.86f, 0.76f), new(0.38f, 0.74f, 1), new(0.72f, 0.55f, 1)];
	private static readonly Vector3 Warning = new(1, 0.64f, 0.38f);
	private readonly Drone[] _drones = new Drone[DroneCount];
	private readonly Bolt[] _bolts = new Bolt[18];
	private readonly Dictionary<Entity, Drone> _targets = [];
	private readonly List<Entity> _shields = new(56);
	private readonly Random _random = new();
	private Entity _pilot, _courier;
	private RigidBody2D _pilotBody = null!, _courierBody = null!;
	private TextRenderer _cue = null!;
	private float _marchX, _marchY, _direction, _enemyCooldown, _shotCooldown, _safe, _courierCooldown, _ready, _combatClock;
	private int _wave, _alive, _score, _cells, _hits, _erasures, _drops, _bonus, _queries, _shots;
	private bool _courierActive, _nextWave;
	private sealed class Drone(Entity entity, SpriteRenderer art, RigidBody2D body, Vector2 home, int col, int row)
	{
		internal readonly Entity Entity = entity;
		internal readonly SpriteRenderer Art = art;
		internal readonly RigidBody2D Body = body;
		internal readonly Vector2 Home = home;
		internal readonly int Col = col, Row = row;
		internal int Hp;
	}
	private sealed class Bolt(Entity entity, SpriteRenderer art)
	{
		internal readonly Entity Entity = entity;
		internal readonly SpriteRenderer Art = art;
		internal Vector2 Position;
		internal int Team;
	}
	protected override string Title => "Last Stand";
	protected override string Subtitle => "RELAY DEFENSE";
	protected override string Brief => "THREE WAVES / HOLD THE RELAY";
	protected override string Controls => "A / D OR ARROWS MOVE    SPACE FIRE";
	protected override string[] Modes => ["CADET / 5 HULL", "VANGUARD / 3 HULL"];
	protected override Vector3 Accent => new(0.43f, 0.96f, 0.91f);
	protected override Vector3 Secondary => new(0.79f, 0.64f, 1);

	protected override void Build()
	{
		Rect("Defense line", 0, DefenseLine, 1120, 2, Warning * 0.61f, 1);
		_pilot = Sprite("Relay interceptor", "Art/Piece3.png", new(0, PilotY), new(58, 42), 12, Accent).Entity;
		_pilotBody = Box(_pilot, new(43, 26), BodyType.Kinematic, 0, PilotLayer, 0);
		_courier = Sprite("Courier craft", "Art/Piece3.png", new(-620, 240), new(76, 26), 8, Warning).Entity;
		_courierBody = Box(_courier, new(68, 21), BodyType.Kinematic, 0, CourierLayer, 0);
		_courier.SetEnabled(false);
		for (int row = 0; row < Rows; row++)
		{
			for (int col = 0; col < Columns; col++)
			{
				int index = row * Columns + col;
				Vector2 home = new((col - 5) * 64, 173 - (Rows - 1 - row) * 42);
				var art = Sprite("Marching drone", $"Art/Piece{row % 3 + 1}.png", home, new(45, 32), 7, Rank[row % 3]);
				var body = Box(art.Entity, new(42, 26), BodyType.Kinematic, 0, DroneLayer, 0);
				var drone = new Drone(art.Entity, art, body, home, col, row);
				_drones[index] = drone;
				_targets.Add(art.Entity, drone);
			}
		}
		for (int i = 0; i < _bolts.Length; i++)
		{
			var art = Rect("Pooled pulse", 0, 0, 6, 17, Accent, 11);
			art.Entity.SetVisible(false);
			_bolts[i] = new Bolt(art.Entity, art);
		}
		_cue = Label("Wave cue", "", 0, -43, 20, Warning);
		_cells = Mode == 0 ? 5 : 3;
		BuildWave();
	}

	private void BuildWave()
	{
		_wave++;
		_alive = DroneCount;
		_marchX = 0; _marchY = 0; _direction = _wave % 2 == 1 ? 1 : -1;
		_shotCooldown = 0;
		_enemyCooldown = 1.1f;
		_courierCooldown = 7 + _wave;
		_ready = 1.0f;
		_combatClock = 0;
		_nextWave = false;
		_cue.Text = $"WAVE {_wave} / {FinalWave}";
		_courierActive = false;
		_courier.SetEnabled(false);
		_safe = 0;
		foreach (var cell in _shields) cell.Destroy();
		_shields.Clear();
		for (int bank = 0; bank < 4; bank++)
		{
			for (int row = 0; row < 3; row++)
			{
				for (int col = 0; col < 5; col++)
				{
					if ((row == 0 && col == 2) || (row == 2 && (col == 0 || col == 4))) continue;
					float x = (bank - 1.5f) * 268 + (col - 2) * 17;
					var art = Rect("Erodible relay shield", x, -161 + row * 13, 16, 12, new(0.37f, 0.63f, 0.84f), 4);
					Box(art.Entity, new(16, 12), BodyType.Static, 0, ShieldLayer, 0);
					_shields.Add(art.Entity);
				}
			}
		}
		foreach (var bolt in _bolts) HideBolt(bolt);
		foreach (var drone in _drones)
		{
			drone.Hp = _wave == 3 && drone.Row == 4 && drone.Col % 2 == 0 ? 2 : 1;
			drone.Entity.Transform.Position = drone.Home;
			drone.Entity.SetEnabled(true);
			drone.Body.SetPosition(drone.Home);
			drone.Art.SetColor(drone.Hp == 2 ? Warning : Rank[drone.Row % 3]);
		}
		Hud();
	}
	private void Hud()
	{
		Status(0, $"RELAY  {_wave} / {FinalWave}");
		Status(1, $"SCORE  {_score:00000}");
		Status(2, $"HULL  {_cells}   DRONES  {_alive:00}");
	}

	protected override void Tick(float dt)
	{
		if (_nextWave)
		{
			if ((_ready -= dt) <= 0) BuildWave();
			return;
		}
		float x = _pilot.Transform.Position.X;
		float requested = Math.Clamp(Axis(0, 1) + Axis(4, 5), -1, 1);
		float next = Math.Clamp(x + requested * dt * 565, LeftEdge + 21, RightEdge - 21);
		_pilotBody.LinearVelocity = new((next - x) / Math.Max(dt, 0.0001f), 0);
		if (_ready > 0)
		{
			_ready -= dt;
			if (_ready <= 0) _cue.Text = "";
			return;
		}
		_combatClock += dt;
		while (_combatClock >= CombatStep && Playing && !_nextWave)
		{
			_combatClock -= CombatStep;
			Combat(x);
		}
	}

	private void Combat(float x)
	{
		_safe -= CombatStep;
		_pilot.SetVisible(_safe <= 0 || (int)(_safe * 16) % 2 == 0);
		_shotCooldown -= CombatStep;
		if (Fire && _shotCooldown <= 0)
		{
			if (SpawnBolt(new(x, PilotY + 23), 1))
			{
				_shots++;
				Sound("Tap", 0.43f);
			}
			_shotCooldown = 0.17f;
		}
		March(CombatStep);
		if (Playing)
		{
			MoveCourier(CombatStep);
			UpdateBolts(CombatStep);
		}
	}

	private void March(float dt)
	{
		float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue;
		foreach (var drone in _drones)
		{
			if (drone.Hp == 0) continue;
			left = Math.Min(left, drone.Home.X);
			right = Math.Max(right, drone.Home.X);
			bottom = Math.Min(bottom, drone.Home.Y);
		}
		float speed = 74 + _wave * 16 + (DroneCount - _alive) * 2 + Mode * 23;
		_marchX += _direction * speed * dt;
		if (_marchX + right > RightEdge - 25 || _marchX + left < LeftEdge + 25)
		{
			_marchX = Math.Clamp(_marchX, LeftEdge + 25 - left, RightEdge - 25 - right);
			_marchY -= Mode == 0 ? 23 : 28;
			_direction *= -1;
			_drops++;
			Sound("Tap", 0.6f, 0.72f);
			if (_marchY + bottom - 13 < DefenseLine)
			{
				Finish("RELAY OVERRUN");
				return;
			}
		}
		Vector2 offset = new(_marchX, _marchY);
		foreach (var drone in _drones)
		{
			if (drone.Hp == 0) continue;
			// The query sees the current marching position before this frame's physics step.
			drone.Body.SetPosition(drone.Home + offset);
		}
		if ((_enemyCooldown -= dt) > 0) return;
		int sector = _random.Next(Columns);
		for (int col = 0; col < Columns; col++)
		{
			int candidate = (col + sector) % Columns;
			Drone? shooter = null;
			for (int row = 0; row < Rows; row++)
			{
				var drone = _drones[row * Columns + candidate];
				if (drone.Hp > 0) { shooter = drone; break; }
			}
			if (shooter is null) continue;
			SpawnBolt(shooter.Home + offset - new Vector2(0, 22), -1);
			break;
		}
		_enemyCooldown = (Mode == 0 ? 1.14f : 0.81f) - _wave * 0.11f;
	}
	private void MoveCourier(float dt)
	{
		if (_courierActive)
		{
			if (_courier.Transform.Position.X < 616) return;
			_courier.SetEnabled(false);
			_courierActive = false;
			_courierCooldown = 11;
			return;
		}
		if ((_courierCooldown -= dt) > 0) return;
		_courier.Transform.Position = new(-605, 233);
		_courier.SetEnabled(true);
		_courierBody.SetPosition(new(-605, 233));
		_courierBody.LinearVelocity = new(230 + 18 * _wave, 0);
		_courierActive = true;
		Sound("Start", 0.38f);
	}
	private bool SpawnBolt(Vector2 position, int team)
	{
		foreach (var bolt in _bolts)
		{
			if (bolt.Team != 0) continue;
			bolt.Team = team;
			bolt.Position = position;
			bolt.Art.SetColor(team > 0 ? Accent : Warning);
			bolt.Entity.Transform.Position = position;
			bolt.Entity.SetVisible(true);
			return true;
		}
		return false;
	}
	private static void HideBolt(Bolt bolt)
	{
		if (bolt.Team == 0) return;
		bolt.Team = 0;
		bolt.Entity.SetVisible(false);
	}
	private void UpdateBolts(float dt)
	{
		foreach (var bolt in _bolts)
		{
			if (bolt.Team == 0) continue;
			Vector2 travel = new(0, bolt.Team * (bolt.Team > 0 ? 1060 : 335 + _wave * 35 + Mode * 75) * dt);
			uint mask = bolt.Team > 0 ? Drones | Shields | Courier : Shields | Pilot;
			_queries++;
			if (World.OverlapBox(bolt.Position + travel * 0.5f, new(5, 13 + MathF.Abs(travel.Y)), Span<Entity>.Empty, layers: mask) != 0 &&
				World.CastBox(bolt.Position, new(5, 13), 0, travel, out var hit, layers: mask))
			{
				OnPulse(hit.Entity);
				HideBolt(bolt);
				if (!Playing || _nextWave) return;
				continue;
			}
			bolt.Position += travel;
			if (MathF.Abs(bolt.Position.Y) > 279) HideBolt(bolt);
			else bolt.Entity.Transform.Position = bolt.Position;
		}
	}
	private void OnPulse(Entity target)
	{
		if (target == _pilot)
		{
			if (_safe > 0) return;
			_safe = 1.35f;
			_cells--;
			Hud();
			Sound("Miss");
			if (_cells == 0) Finish("RELAY LOST");
			return;
		}
		if (target == _courier && _courierActive)
		{
			_courier.SetEnabled(false);
			_courierActive = false;
			_courierCooldown = 11;
			_score += 300;
			_bonus++;
			Hud();
			Sound("Clear", 0.55f);
			return;
		}
		if (_targets.TryGetValue(target, out Drone? drone) && drone.Hp > 0)
		{
			_hits++;
			if (--drone.Hp == 0)
			{
				drone.Entity.SetEnabled(false);
				_alive--;
				_score += 40 + drone.Row * 15;
				Hud();
				Sound("Break", 0.51f);
				if (_alive == 0) CompleteWave();
			}
			else { drone.Art.SetColor(Rank[drone.Row % 3]); Sound("Hit", 0.5f); }
			return;
		}
		if (_shields.Remove(target))
		{
			_erasures++;
			target.SetEnabled(false);
			target.Destroy();
			Sound("Hit", 0.36f, 0.75f);
		}
	}
	private void CompleteWave()
	{
		if (_wave == FinalWave) { Finish("RELAY SECURED"); return; }
		_nextWave = true;
		_ready = 1.25f;
		_pilotBody.LinearVelocity = Vector2.Zero;
		_pilot.SetVisible(true);
		_cue.Text = "WAVE CLEARED";
		Sound("Clear");
	}
	protected override object Snapshot()
	{
		int[] columns = new int[Columns];
		foreach (var drone in _drones) if (drone.Hp > 0) columns[drone.Col]++;
		return new { Wave = _wave, Alive = _alive, Score = _score, Cells = _cells, Hits = _hits, Shields = _shields.Count, Erosion = _erasures,
			Drops = _drops, Bonus = _bonus, Queries = _queries, Shots = _shots, X = _pilot.Transform.Position.X,
			MarchX = _marchX, MarchY = _marchY, Direction = _direction, Courier = _courierActive, CourierX = _courier.Transform.Position.X,
			Ready = _ready <= 0, Columns = columns };
	}
}
