using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class RicochetTanks : ArcadeGame
{
	private const float HalfWidth = 568, HalfHeight = 256;
	private const int StoneLayer = 0, AmberLayer = 1, JadeLayer = 2, AmberShellLayer = 3, JadeShellLayer = 4;
	private const uint Stone = 1u << StoneLayer;
	private static readonly Vector2 HullSize = new(62, 47);
	private static readonly Vector3 CoverColor = new(0.65f, 0.66f, 0.47f);
	private static readonly (float X, float Y, float Angle)[][] Arenas =
	[
		[(-105, 145, 23), (105, -145, -23), (0, 0, 35)],
		[(-122, -120, -25), (122, 120, 25), (0, -8, -42)],
		[(-200, 130, 20), (200, -130, 20), (13, 0, 55)],
	];
	private readonly Vehicle[] _tanks = new Vehicle[2];
	private readonly List<Shell> _shells = new(18);
	private readonly Dictionary<Entity, Cover> _cover = [];
	private readonly int[] _wins = new int[2];
	private TextRenderer _cue = null!;
	private int _round, _shots, _bounces, _hits, _broken, _ownerContacts, _stops;
	private float _startDelay, _roundDelay;
	private bool _ending, _terrainCleared;
	private sealed class Vehicle(Entity hull, Entity turret, Entity guide, RigidBody2D body, float hullAngle)
	{
		internal readonly Entity Hull = hull, Turret = turret, Guide = guide;
		internal readonly RigidBody2D Body = body;
		internal readonly float HullAngle = hullAngle;
		internal float Aim, Cooldown;
		internal int Health;
	}
	private sealed class Cover(SpriteRenderer art)
	{
		internal readonly SpriteRenderer Art = art;
		internal int Health = 2;
	}
	private sealed class Shell(Entity entity, RigidBody2D body, int owner)
	{
		internal readonly Entity Entity = entity;
		internal readonly RigidBody2D Body = body;
		internal readonly int Owner = owner;
		internal float Time = 4.8f;
		internal int Bounces;
		internal bool Spent;
	}

	protected override string Title => "Ricochet Tanks";
	protected override string Subtitle => "QUARRY RANGE";
	protected override string Brief => "BANK SHOTS / THREE ROUND WINS CLAIM THE RANGE";
	protected override string Controls => Mode == 0 ? "WASD DRIVE   Q / E AIM   SPACE FIRE" : "WASD Q / E SPACE    ARROWS K / L RIGHT CTRL";
	protected override string[] Modes => ["SOLO / RANGE DRONE", "LOCAL DUEL"];
	protected override Vector3 Accent => new(0.93f, 0.83f, 0.39f);
	protected override Vector3 Secondary => new(0.48f, 0.93f, 0.68f);

	protected override void Build()
	{
		for (int side = -1; side <= 1; side += 2)
		{
			Boundary(new(side * (HalfWidth + 7), 0), new(14, 2 * HalfHeight + 28));
			Boundary(new(0, side * (HalfHeight + 7)), new(2 * HalfWidth, 14));
		}
		for (int player = 0; player < 2; player++)
		{
			float hullAngle = player == 0 ? 16 : 196;
			var hull = Sprite("Range vehicle", "Art/Piece1.png", SpawnPoint(player), HullSize + new Vector2(7), 10, ColorFor(player)).Entity;
			hull.Transform.Rotation = hullAngle;
			uint enemyShell = 1u << (player == 0 ? JadeShellLayer : AmberShellLayer);
			var body = Box(hull, HullSize, BodyType.Kinematic, 0, player == 0 ? AmberLayer : JadeLayer, enemyShell);
			var turret = Rect("Turret barrel", 0, 0, 46, 9, ColorFor(player), 12).Entity;
			var guide = Rect("Aim line", 0, 0, 29, 2, ColorFor(player) * 0.6f, 8).Entity;
			_tanks[player] = new Vehicle(hull, turret, guide, body, hullAngle);
		}
		_cue = Label("Round cue", "", 0, -202, 16, Paper);
		BeginRound();
	}

	private void Boundary(Vector2 position, Vector2 size)
	{
		var wall = Rect("Quarry boundary", position.X, position.Y, size.X, size.Y, CoverColor * 0.55f).Entity;
		Box(wall, size, BodyType.Static, 1, StoneLayer, (1u << AmberShellLayer) | (1u << JadeShellLayer));
	}

	private Vector3 ColorFor(int side) => side == 0 ? Accent : Secondary;
	private static Vector2 SpawnPoint(int side) => new(side == 0 ? -420 : 420, 0);
	private static Vector2 Unit(float degrees)
	{
		float radians = degrees * MathF.PI / 180;
		return new(MathF.Cos(radians), MathF.Sin(radians));
	}

	private void BeginRound()
	{
		int layout = _round % Arenas.Length;
		_round++;
		foreach (var (x, y, angle) in Arenas[layout])
		{
			var sprite = Sprite("Brittle barricade", "Art/Piece3.png", new(x, y), new(126, 62), 5, CoverColor);
			sprite.Entity.Transform.Rotation = angle;
			Box(sprite.Entity, new(124, 59), BodyType.Static, 1, StoneLayer, (1u << AmberShellLayer) | (1u << JadeShellLayer));
			_cover.Add(sprite.Entity, new Cover(sprite));
		}
		for (int i = 0; i < 2; i++)
		{
			var tank = _tanks[i];
			tank.Body.SetPosition(SpawnPoint(i));
			tank.Hull.Transform.Position = SpawnPoint(i);
			tank.Health = 3;
			tank.Aim = i * 180;
			tank.Cooldown = 0.35f;
			PlaceTurret(tank);
		}
		_startDelay = 0.8f;
		_ending = false;
		_terrainCleared = false;
		_cue.Text = $"ROUND {_round} / READY";
		Hud();
	}

	private void Hud()
	{
		Status(0, $"AMBER  {_wins[0]}  |  CELLS {_tanks[0].Health}");
		Status(1, $"ROUND {_round}");
		Status(2, $"JADE  {_wins[1]}  |  CELLS {_tanks[1].Health}");
	}
	protected override void Tick(float dt)
	{
		UpdateShells(dt);
		if (_tanks[0].Health == 0 || _tanks[1].Health == 0)
		{
			EndRound(dt);
			return;
		}
		_startDelay -= dt;
		if (_startDelay > 0) return;
		if (_startDelay > -dt) _cue.Text = "";
		UpdateTank(0, new(Axis(0, 1), Axis(3, 2)), AxisKeys(81, 69), Fire, dt);
		if (Mode == 1) UpdateTank(1, new(Axis(4, 5), Axis(7, 6)), AxisKeys(75, 76), AltFire || Input.GetKey(345), dt);
		else DriveDrone(dt);
	}
	private static float AxisKeys(int left, int right) => (Input.GetKey(left) ? 1 : 0) - (Input.GetKey(right) ? 1 : 0);

	private void UpdateTank(int side, Vector2 move, float aim, bool fire, float dt)
	{
		var tank = _tanks[side];
		tank.Cooldown = Math.Max(0, tank.Cooldown - dt);
		tank.Aim = MathF.IEEERemainder(tank.Aim + aim * dt * 180, 360);
		Vector2 p = tank.Hull.Transform.Position;
		Vector2 wish = move.LengthSquared() > 1 ? Vector2.Normalize(move) : move;
		// Sweep at least as far as the next native fixed step can move this kinematic body.
		float step = Math.Max(dt, 1f / 60);
		uint obstacles = Stone | (1u << (side == 0 ? JadeLayer : AmberLayer));
		Vector2 travel = wish * (270 * step);
		if (travel != Vector2.Zero && World.CastBox(p, HullSize, tank.HullAngle, travel, out var hit, layers: obstacles))
		{
			_stops++;
			travel *= Math.Clamp(hit.Fraction - 0.09f, 0, 1);
		}
		tank.Body.LinearVelocity = travel / step;
		PlaceTurret(tank);
		if (fire && tank.Cooldown <= 0) FireShell(side, p, Unit(tank.Aim));
	}

	private void DriveDrone(float dt)
	{
		Vehicle drone = _tanks[1];
		Vector2 origin = drone.Hull.Transform.Position, target = _tanks[0].Hull.Transform.Position;
		bool blocked = World.Raycast(origin, target - origin, out _, drone.Hull, Stone);
		Vector2 aimPoint = target;
		if (blocked) aimPoint.Y = (target.Y < 0 ? -1 : 1) * 2 * HalfHeight - target.Y;
		Vector2 delta = aimPoint - origin;
		float wanted = MathF.Atan2(delta.Y, delta.X) * 180 / MathF.PI;
		float error = MathF.IEEERemainder(wanted - drone.Aim, 360);
		float preferredY = blocked ? MathF.Sin(_round * 1.86f) * 175 : target.Y * 0.72f;
		Vector2 move = new(Math.Clamp((350 - origin.X) / 70, -0.45f, 0.45f), Math.Clamp((preferredY - origin.Y) / 85, -0.72f, 0.72f));
		UpdateTank(1, move, Math.Clamp(error / 23, -0.70f, 0.70f), MathF.Abs(error) < 9, dt);
	}

	private static void PlaceTurret(Vehicle tank)
	{
		Vector2 basePoint = tank.Hull.Transform.Position, heading = Unit(tank.Aim);
		tank.Turret.Transform.State = new() { Position = basePoint + heading * 14, Rotation = tank.Aim, Scale = Vector2.One };
		tank.Guide.Transform.State = new() { Position = basePoint + heading * 54, Rotation = tank.Aim, Scale = Vector2.One };
	}

	private void FireShell(int side, Vector2 origin, Vector2 direction)
	{
		var tank = _tanks[side];
		tank.Cooldown = side == 1 && Mode == 0 ? 0.8f : 0.39f;
		if (_shells.Count == 18) return;
		int shellLayer = side == 0 ? AmberShellLayer : JadeShellLayer;
		uint enemy = 1u << (side == 0 ? JadeLayer : AmberLayer);
		var entity = Sprite("Ricochet shell", "Art/Piece0.png", origin + direction * 28, new(17), 14, ColorFor(side)).Entity;
		var body = Ball(entity, 7, 1, shellLayer, Stone | enemy);
		var shell = new Shell(entity, body, side);
		_shells.Add(shell);
		entity.AddBehaviour<Impact>().Began = other => ImpactShell(shell, other);
		body.LinearVelocity = direction * 815;
		_shots++;
		Sound("Tap", 0.55f);
	}
	private void ImpactShell(Shell shell, Entity other)
	{
		if (shell.Spent || _ending) return;
		if (other == _tanks[shell.Owner].Hull) { _ownerContacts++; return; }
		Vehicle defender = _tanks[1 - shell.Owner];
		if (other == defender.Hull)
		{
			if (defender.Health > 0) defender.Health--;
			shell.Spent = true;
			_hits++;
			Hud();
			Sound("Hit");
			return;
		}
		_bounces++;
		shell.Spent = ++shell.Bounces > 3;
		if (_cover.TryGetValue(other, out Cover? cover))
		{
			if (--cover.Health == 0)
			{
				_cover.Remove(other);
				other.Destroy();
				_broken++;
				Sound("Break");
			}
			else { cover.Art.SetColor(ColorFor(shell.Owner)); Sound("Hit", 0.5f); }
		}
		else Sound("Tap", 0.45f);
	}
	private void UpdateShells(float dt)
	{
		for (int i = _shells.Count - 1; i >= 0; i--)
		{
			var shell = _shells[i];
			shell.Time -= dt;
			if (!shell.Spent && shell.Time > 0) continue;
			shell.Entity.Destroy();
			_shells.RemoveAt(i);
		}
	}
	private void EndRound(float dt)
	{
		if (!_ending)
		{
			_ending = true;
			_roundDelay = 1.25f;
			foreach (var tank in _tanks) tank.Body.LinearVelocity = Vector2.Zero;
			foreach (var shell in _shells) shell.Spent = true;
			if (_tanks[0].Health == 0 && _tanks[1].Health == 0) _cue.Text = "DRAW / ROUND REPLAY";
			else
			{
				int winner = _tanks[0].Health == 0 ? 1 : 0;
				_wins[winner]++;
				_cue.Text = winner == 0 ? "AMBER TAKES THE ROUND" : "JADE TAKES THE ROUND";
				Hud();
				Sound("Clear");
			}
		}
		if ((_roundDelay -= dt) > 0) return;
		if (_wins[0] == 3 || _wins[1] == 3)
		{
			Finish(_wins[0] == 3 ? "AMBER WINS" : "JADE WINS");
			return;
		}
		if (!_terrainCleared)
		{
			foreach (var cover in _cover.Keys) cover.Destroy();
			_cover.Clear();
			_terrainCleared = true;
			if (_tanks[0].Health == 0 && _tanks[1].Health == 0) _round--;
			return;
		}
		BeginRound();
	}

	protected override object Snapshot()
	{
		Vector2 a = _tanks[0].Hull.Transform.Position, b = _tanks[1].Hull.Transform.Position;
		return new { Round = _round, Amber = _wins[0], Jade = _wins[1], AmberCells = _tanks[0].Health, JadeCells = _tanks[1].Health,
			Ax = a.X, Ay = a.Y, Bx = b.X, By = b.Y, Aim = _tanks[0].Aim, JadeAim = _tanks[1].Aim, Shots = _shots, Bounces = _bounces,
			Hits = _hits, Broken = _broken, Cover = _cover.Count, OwnerContacts = _ownerContacts, Stops = _stops,
			Ending = _ending, Ready = _startDelay <= 0, Countdown = _startDelay, AmberDrive = Axis(3, 2), JadeDrive = Axis(7, 6),
			AmberVelocity = _tanks[0].Body.LinearVelocity.Y, JadeVelocity = _tanks[1].Body.LinearVelocity.Y };
	}
}
