using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class SwarmFormation : ArcadeGame
{
	private const float Step = 1f / 60, PilotY = -225;
	private const int SquadronLayer = 9;
	private const uint Squadron = 1u << SquadronLayer;
	private static readonly Vector3 Beam = new(1, 0.42f, 0.70f);
	private readonly Enemy[] _enemies = new Enemy[36];
	private readonly Bolt[] _bolts = new Bolt[32];
	private readonly Entity[] _rays = new Entity[11];
	private readonly Dictionary<Entity, Enemy> _targets = [];
	private Entity _pilot, _wing, _captive;
	private Enemy? _carrier;
	private TextRenderer _cue = null!;
	private float _clock, _time, _delay, _friendlyTimer, _hostileTimer, _sortieTimer, _safe, _pilotX, _exposure;
	private int _wave, _alive, _hulls, _score, _entries, _dives, _captures, _rescues, _doubleVolleys, _hits;
	private bool _paired, _transition, _tractorUsed;
	private enum Flight { Entry, Formation, Dive, Tractor, Return, Gone }
	private sealed class Enemy(SpriteRenderer art, RigidBody2D body, int index)
	{
		internal readonly SpriteRenderer Art = art;
		internal readonly RigidBody2D Body = body;
		internal readonly int Index = index;
		internal Entity Entity => Art.Entity;
		internal Vector2 Position, Start, End;
		internal Flight Flight;
		internal float Age;
		internal bool Crown;
	}
	private sealed class Bolt(SpriteRenderer art)
	{
		internal readonly SpriteRenderer Art = art;
		internal Vector2 Point, Velocity;
		internal int Team;
	}
	protected override string Title => "Swarm Formation";
	protected override string Subtitle => "ORCHID RESERVE SQUADRON";
	protected override string Brief => "BREAK THREE FORMATIONS / RESCUE CAPTURED PILOTS";
	protected override string Controls => "A / D OR ARROWS MOVE    SPACE FIRE";
	protected override string[] Modes => ["ESCORT / 5 HULLS", "INTERCEPT / 3 HULLS"];
	protected override Vector3 Accent => new(1f, 0.63f, 0.82f);
	protected override Vector3 Secondary => new(0.56f, 0.78f, 1);

	protected override void Build()
	{
		_pilot = Sprite("Reserve craft", "Art/Piece1.png", new(0, PilotY), new(55, 42), 18, Secondary).Entity;
		_wing = Sprite("Rescued wingmate", "Art/Piece1.png", new(35, PilotY), new(49, 41), 17, Accent).Entity;
		_wing.SetVisible(false);
		_captive = Sprite("Tethered craft", "Art/Piece1.png", Vector2.Zero, new(30, 26), 15, Beam).Entity;
		_captive.SetVisible(false);
		for (int i = 0; i < _enemies.Length; i++)
		{
			var art = Sprite("Moth squadron member", (i % 6 == 2 || i % 6 == 3) && i >= 12 ? "Art/Piece3.png" : "Art/Piece2.png",
				Vector2.Zero, new(51, 34), 11, Accent);
			var body = Box(art.Entity, new(42, 26), BodyType.Kinematic, layer: SquadronLayer, mask: 0);
			var enemy = new Enemy(art, body, i);
			_enemies[i] = enemy;
			_targets.Add(enemy.Entity, enemy);
			enemy.Entity.SetEnabled(false);
		}
		for (int i = 0; i < _rays.Length; i++)
		{
			_rays[i] = Rect("Tractor scan line", 0, 0, 96, 2, Beam * (0.45f + i * 0.045f), 5).Entity;
			_rays[i].SetVisible(false);
		}
		for (int i = 0; i < _bolts.Length; i++)
		{
			var art = Sprite("Pooled wing pulse", "Art/Piece0.png", Vector2.Zero, new(8, 16), 19, Accent);
			art.Entity.SetVisible(false);
			_bolts[i] = new Bolt(art);
		}
		_cue = Label("Squadron message", "", 0, -276, 16, Paper);
		_hulls = Mode == 0 ? 5 : 3;
		BeginWave();
	}

	private Vector2 Slot(Enemy enemy) => new((enemy.Index % 6 - 2.5f) * 90 + MathF.Sin(_time * 1.8f) * 65,
		49 + enemy.Index / 6 * 34 + MathF.Sin(_time * 2.2f + enemy.Index * 0.13f) * 6);

	private void BeginWave()
	{
		_wave++;
		_time = 0;
		_alive = 18 + 6 * _wave;
		_delay = 0.62f;
		_sortieTimer = 4.0f;
		_hostileTimer = 2.5f;
		_transition = _tractorUsed = false;
		_cue.Text = $"FLIGHT {_wave} / 3";
		for (int i = 0; i < _enemies.Length; i++)
		{
			var fighter = _enemies[i];
			fighter.Crown = i == 14 || i == 21;
			fighter.Age = -i * 0.088f;
			fighter.Flight = i < _alive ? Flight.Entry : Flight.Gone;
			fighter.Position = new(i % 2 == 0 ? -614 : 614, 215 - (i % 6) * 10);
			fighter.Art.SetColor(fighter.Crown ? Beam : i % 2 == 0 ? Accent : Secondary);
			fighter.Entity.Transform.Position = fighter.Position;
			fighter.Entity.SetEnabled(i < _alive);
			fighter.Body.SetPosition(fighter.Position);
		}
		Hud();
	}

	protected override void Tick(float dt)
	{
		_clock += dt;
		while (_clock >= Step && Playing)
		{
			_clock -= Step;
			Simulate();
		}
	}

	private void Simulate()
	{
		_time += Step;
		_safe -= Step;
		_friendlyTimer -= Step;
		MovePilot();
		if (_delay > 0)
		{
			_delay -= Step;
			if (_delay <= 0)
			{
				if (_transition) BeginWave();
				else _cue.Text = "";
			}
			if (_transition) return;
		}
		if (Fire && _friendlyTimer <= 0 && _delay <= 0)
		{
			Shoot(new(_pilotX, PilotY + 24), new(0, 875), 1);
			if (_paired)
			{
				Shoot(new(_pilotX + 42, PilotY + 24), new(0, 875), 1);
				_doubleVolleys++;
			}
			_friendlyTimer = 0.14f;
			Sound("Tap", 0.24f);
		}
		if ((_sortieTimer -= Step) <= 0) Dispatch();
		bool scanning = false;
		foreach (var fighter in _enemies)
		{
			if (fighter.Flight == Flight.Gone) continue;
			Vector2 previous = fighter.Position;
			fighter.Age += Step;
			UpdateFlight(fighter);
			if (!Playing) return;
			if (fighter.Flight == Flight.Tractor) scanning = UpdateTractor(fighter);
			fighter.Art.FlipX = fighter.Position.X < previous.X;
			fighter.Body.SetPosition(fighter.Position);
		}
		if (!scanning) SetBeam(false, Vector2.Zero);
		if (_carrier is not null) _captive.Transform.Position = _carrier.Position - new Vector2(0, 32);
		if ((_hostileTimer -= Step) <= 0) FireHostile();
		UpdateBolts();
		if (!Playing || _alive > 0) return;
		if (_wave == 3) Finish("FORMATION BROKEN");
		else
		{
			_transition = true;
			_delay = 1.35f;
			_cue.Text = "FORMATION BROKEN";
			foreach (var bolt in _bolts) Hide(bolt);
			Sound("Clear");
		}
	}

	private void MovePilot()
	{
		float move = Math.Clamp(Axis(0, 1) + Axis(4, 5), -1, 1);
		_pilotX = Math.Clamp(_pilotX + move * (515 * Step), -537, _paired ? 497 : 537);
		_pilot.Transform.Position = new(_pilotX, PilotY);
		_wing.Transform.Position = new(_pilotX + 42, PilotY);
		bool visible = _safe <= 0 || (int)(_safe * 14) % 2 == 0;
		_pilot.SetVisible(visible);
		_wing.SetVisible(_paired && visible);
	}

	private void Dispatch()
	{
		Enemy? fighter = null;
		bool tractor = !_tractorUsed && !_paired && _carrier is null && _hulls > 1;
		if (tractor) fighter = Array.Find(_enemies, item => item.Crown && item.Flight == Flight.Formation);
		fighter ??= Array.FindLast(_enemies, item => item.Flight == Flight.Formation);
		if (fighter is null) { _sortieTimer = 0.42f; return; }
		fighter.Start = fighter.Position;
		fighter.End = new(_pilotX, -64);
		fighter.Age = 0;
		tractor &= fighter.Crown;
		fighter.Flight = tractor ? Flight.Tractor : Flight.Dive;
		_tractorUsed |= tractor;
		if (!tractor) _dives++;
		Sound("Start", 0.42f, tractor ? 0.77f : 1.16f);
		_sortieTimer = tractor ? 4.9f : 2.45f - Mode * 0.48f - _wave * 0.23f;
	}

	private void UpdateFlight(Enemy fighter)
	{
		Vector2 slot = Slot(fighter);
		switch (fighter.Flight)
		{
			case Flight.Entry:
			{
				float t = Math.Clamp(fighter.Age / 1.36f, 0, 1);
				float side = fighter.Index % 2 == 0 ? -1 : 1;
				fighter.Position = Curve(new(side * 614, 215 - (fighter.Index % 6) * 10), new(side * 326, 287),
					new(-side * 330, -73 + fighter.Index / 6 * 22), slot, t);
				if (t >= 1) { fighter.Flight = Flight.Formation; _entries++; }
				break;
			}
			case Flight.Formation:
				fighter.Position = slot;
				break;
			case Flight.Dive:
			{
				float t = Math.Clamp(fighter.Age / (1.85f - Mode * 0.22f), 0, 1);
				float side = fighter.Index % 2 == 0 ? -1 : 1;
				fighter.Position = Curve(fighter.Start, new(fighter.Start.X + side * 190, -50),
					new(fighter.End.X - side * 176, PilotY - 178), slot, t);
				if (t >= 1) fighter.Flight = Flight.Formation;
				if (_safe <= 0 && Vector2.DistanceSquared(fighter.Position, new(_pilotX, PilotY)) < 31 * 31) Hurt();
				break;
			}
			case Flight.Tractor:
			{
				float t = Math.Clamp(fighter.Age / 1.06f, 0, 1);
				fighter.Position = Curve(fighter.Start, new(fighter.Start.X - 98, 41), fighter.End + new Vector2(0, 48), fighter.End, t);
				break;
			}
			case Flight.Return:
			{
				float t = Math.Clamp(fighter.Age / 1.13f, 0, 1);
				fighter.Position = Vector2.Lerp(fighter.Start, slot, t * t * (3 - 2 * t));
				if (t >= 1) fighter.Flight = Flight.Formation;
				break;
			}
		}
	}

	private bool UpdateTractor(Enemy fighter)
	{
		bool scanning = fighter.Age >= 1.0f && fighter.Age < 2.65f && _carrier is null && !_paired;
		if (scanning)
		{
			SetBeam(true, fighter.Position);
			if (MathF.Abs(fighter.Position.X - _pilotX) < 39 && _safe <= 0) _exposure += Step;
			else _exposure = 0;
			if (_exposure > 0.28f && _hulls > 1)
			{
				_hulls--;
				_captures++;
				_safe = 1.25f;
				_carrier = fighter;
				_captive.SetVisible(true);
				_cue.Text = "PILOT CAPTURED / HIT THE CARRIER";
				Sound("Miss");
				Hud();
			}
		}
		if (_carrier != fighter && fighter.Age < 2.65f) return scanning;
		_exposure = 0;
		fighter.Start = fighter.Position;
		fighter.Flight = Flight.Return;
		fighter.Age = 0;
		return false;
	}

	private void SetBeam(bool visible, Vector2 point)
	{
		for (int i = 0; i < _rays.Length; i++)
		{
			var entity = _rays[i];
			entity.SetVisible(visible);
			if (!visible) continue;
			float factor = (i + 1) / (float)_rays.Length;
			entity.Transform.State = new()
			{
				Position = new(point.X, float.Lerp(point.Y, PilotY + 10, factor)),
				Scale = new(0.27f + 0.73f * factor, 1)
			};
		}
	}

	private static Vector2 Curve(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
	{
		Vector2 p = Vector2.Lerp(a, b, t), q = Vector2.Lerp(b, c, t), r = Vector2.Lerp(c, d, t);
		return Vector2.Lerp(Vector2.Lerp(p, q, t), Vector2.Lerp(q, r, t), t);
	}

	private void FireHostile()
	{
		var shooter = Array.Find(_enemies, fighter => (fighter.Flight is Flight.Dive or Flight.Formation) && MathF.Abs(fighter.Position.X - _pilotX) < 205);
		_hostileTimer = Math.Max(0.40f, 1.35f - _wave * 0.15f - Mode * 0.26f);
		if (shooter is null) return;
		Vector2 direction = new(_pilotX - shooter.Position.X, PilotY - shooter.Position.Y);
		if (direction.LengthSquared() < 900) return;
		Shoot(shooter.Position, Vector2.Normalize(direction) * (274 + _wave * 31 + Mode * 45), -1);
	}

	private void Shoot(Vector2 point, Vector2 velocity, int team)
	{
		foreach (var bolt in _bolts)
		{
			if (bolt.Team != 0) continue;
			bolt.Point = point; bolt.Velocity = velocity; bolt.Team = team;
			bolt.Art.SetColor(team == 1 ? Secondary : Beam);
			bolt.Art.Entity.Transform.Position = point;
			bolt.Art.Entity.SetVisible(true);
			return;
		}
	}
	private static void Hide(Bolt bolt) { bolt.Team = 0; bolt.Art.Entity.SetVisible(false); }
	private void UpdateBolts()
	{
		foreach (var bolt in _bolts)
		{
			if (bolt.Team == 0) continue;
			Vector2 travel = bolt.Velocity * Step;
			if (bolt.Team == 1 && World.CastBox(bolt.Point, new(6, 13), 0, travel, out var hit, layers: Squadron) &&
				_targets.TryGetValue(hit.Entity, out var enemy) && enemy.Flight != Flight.Gone)
			{
				Remove(enemy);
				Hide(bolt);
				continue;
			}
			bolt.Point += travel;
			if (bolt.Team == -1 && _safe <= 0 && MathF.Abs(bolt.Point.Y - PilotY) < 18 &&
				(MathF.Abs(bolt.Point.X - _pilotX) < 22 || (_paired && MathF.Abs(bolt.Point.X - _pilotX - 42) < 22)))
			{
				Hurt();
				Hide(bolt);
				if (!Playing) return;
				continue;
			}
			if (MathF.Abs(bolt.Point.Y) > 274 || MathF.Abs(bolt.Point.X) > 588) Hide(bolt);
			else bolt.Art.Entity.Transform.Position = bolt.Point;
		}
	}
	private void Remove(Enemy fighter)
	{
		fighter.Flight = Flight.Gone;
		fighter.Entity.SetEnabled(false);
		_alive--;
		_hits++;
		_score += fighter.Crown ? 240 : 100;
		if (_carrier == fighter)
		{
			_carrier = null;
			_captive.SetVisible(false);
			_rescues++;
			_paired = true;
			_cue.Text = "WINGMATE RESCUED / DUAL FIRE";
			Sound("Clear");
		}
		else Sound("Break", 0.49f);
		Hud();
	}
	private void Hurt()
	{
		_safe = 1.5f;
		if (_paired) { _paired = false; _cue.Text = ""; }
		else _hulls--;
		Sound("Miss", 0.58f);
		Hud();
		if (_hulls <= 0) Finish("RESERVE LOST");
	}
	private void Hud()
	{
		Status(0, $"FLIGHT {_wave} / 3   HULL {_hulls}");
		Status(1, $"SCORE {_score:00000}");
		Status(2, $"SWARM {_alive:00}   {(_paired ? "DUAL" : _carrier is null ? "SOLO" : "TETHER")}");
	}
	protected override object Snapshot() => new
	{
		Wave = _wave, Alive = _alive, Entries = _entries, Dives = _dives, Hits = _hits, Hulls = _hulls, X = _pilotX,
		Captures = _captures, Rescues = _rescues, Dual = _paired, DoubleVolleys = _doubleVolleys, CarrierX = _carrier?.Position.X,
		Targets = _enemies.Where(enemy => enemy.Flight != Flight.Gone).Select(enemy => new { X = enemy.Position.X, Y = enemy.Position.Y }).ToArray()
	};
}
