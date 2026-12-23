using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class CityShield : ArcadeGame
{
	private const int FragmentLayer = 6;
	private const uint Fragments = 1u << FragmentLayer;
	private const float Step = 1f / 60, Shore = -224;
	private static readonly float[] DistrictX = [-320, 0, 320];
	private static readonly int[] WaveCount = [12, 18, 24];
	private static readonly Vector3 Amber = new(1, 0.65f, 0.34f), Chain = new(0.63f, 0.81f, 1);
	private readonly Meteor[] _meteors = new Meteor[28];
	private readonly Dome[] _domes = new Dome[40];
	private readonly Payload[] _payloads = new Payload[10];
	private readonly Entity[] _hitBuffer = new Entity[28];
	private readonly Dictionary<Entity, Meteor> _byEntity = [];
	private readonly SpriteRenderer[] _districts = new SpriteRenderer[3];
	private readonly int[] _health = new int[3];
	private Entity _reticle, _reticleRing;
	private Vector2 _aim = new(0, 70), _oldPointer;
	private TextRenderer _cue = null!;
	private float _clock, _entryDelay, _schedule;
	private int _wave, _fired, _charges, _score, _intercepts, _chains, _damage, _nativeQueries, _created, _decisionSource;
	private bool _mouseHeld, _fireHeld, _launch, _transition;
	private sealed class Meteor(Entity root, Entity tail, RigidBody2D body)
	{
		internal readonly Entity Root = root, Tail = tail;
		internal readonly RigidBody2D Body = body;
		internal Vector2 Start, Position;
		internal int District;
		internal float Time, Duration, Drift;
		internal bool Active;
	}
	private sealed class Dome(SpriteRenderer art)
	{
		internal readonly SpriteRenderer Art = art;
		internal Vector2 Position;
		internal float Age, Radius;
		internal bool Active, Child;
	}
	private sealed class Payload(Entity orb, Entity trace)
	{
		internal readonly Entity Orb = orb, Trace = trace;
		internal Vector2 Origin, Target;
		internal float Time, Duration;
		internal bool Active;
	}
	protected override string Title => "City Shield";
	protected override string Subtitle => "TIDELINE DEFLECTION ARRAY";
	protected override string Brief => "THREE METEOR SQUALLS / PROTECT THE HARBOR";
	protected override string Controls => "MOUSE + CLICK AIM / LAUNCH    ARROWS + SPACE";
	protected override string[] Modes => ["HARBOR", "NIGHT WATCH"];
	protected override Vector3 Accent => new(0.49f, 0.95f, 0.83f);
	protected override Vector3 Secondary => Amber;

	protected override void Build()
	{
		Rect("Harbor horizon", 0, -259, 1129, 31, new(0.13f, 0.23f, 0.24f), 0);
		for (int i = 0; i < 11; i++) Rect("Quay reflection", (i - 5) * 101, -252 - i % 2 * 10, 56, 1, Accent * 0.23f, 1);
		for (int i = 0; i < DistrictX.Length; i++)
		{
			_health[i] = Mode == 0 ? 3 : 2;
			_districts[i] = Sprite("Harbor district", "Art/Piece3.png", new(DistrictX[i], -214), new(162, 94), 4, Accent);
		}
		for (int i = -1; i <= 1; i += 2) Sprite("Deflection station", "Art/Piece1.png", new(i * 487, -211), new(55), 5, Secondary);
		_reticleRing = Sprite("Aim halo", "Art/Piece0.png", _aim, new(34), 19, Accent).Entity;
		_reticle = Rect("Aim center", 0, 70, 4, 4, Paper, 20).Entity;
		for (int i = 0; i < _meteors.Length; i++)
		{
			var art = Sprite("Meteor fragment", "Art/Piece2.png", Vector2.Zero, new(19, 24), 8, Amber);
			var body = Box(art.Entity, new(14, 18), BodyType.Kinematic, layer: FragmentLayer, mask: 0);
			var trail = Rect("Meteor contrail", 0, 0, 3, 33, Amber * 0.62f, 7).Entity;
			var meteor = new Meteor(art.Entity, trail, body);
			_meteors[i] = meteor;
			_byEntity.Add(meteor.Root, meteor);
			Deactivate(meteor);
		}
		for (int i = 0; i < _domes.Length; i++)
		{
			var art = Sprite("Deflection ring", "Art/Piece0.png", Vector2.Zero, new(2), 14, Accent);
			art.Entity.SetVisible(false);
			_domes[i] = new Dome(art);
		}
		for (int i = 0; i < _payloads.Length; i++)
		{
			var orb = Rect("Station payload", 0, 0, 9, 9, Paper, 13).Entity;
			var trace = Rect("Station trace", 0, 0, 3, 1, Accent * 0.48f, 11).Entity;
			orb.SetVisible(false); trace.SetVisible(false);
			_payloads[i] = new Payload(orb, trace);
		}
		_cue = Label("Squall heading", "", 0, 233, 19, Accent);
		_oldPointer = Input.PointerPosition;
		StartWave();
	}

	private void StartWave()
	{
		_wave++;
		_fired = 0;
		_charges = (Mode == 0 ? 15 : 10) + _wave * 2;
		_entryDelay = 0.9f;
		_schedule = 0.2f;
		_transition = false;
		_cue.Text = $"SQUALL {_wave} / 3";
		Hud();
	}

	protected override void Tick(float dt)
	{
		Vector2 mouse = Input.PointerPosition;
		bool clicked = Input.GetMouseButton(0);
		bool fired = Fire;
		Vector2 steer = new(Math.Clamp(Axis(0, 1) + Axis(4, 5), -1, 1), Math.Clamp(Axis(3, 2) + Axis(7, 6), -1, 1));
		if (steer != Vector2.Zero)
		{
			_aim += steer * (525 * dt);
			_decisionSource = 1;
		}
		else if (clicked || mouse != _oldPointer) { _aim = mouse; _decisionSource = 2; }
		_oldPointer = mouse;
		_aim = Vector2.Clamp(_aim, new(-552, -172), new(552, 249));
		_reticle.Transform.Position = _aim;
		_reticleRing.Transform.Position = _aim;
		_launch |= (clicked && !_mouseHeld) || (fired && !_fireHeld);
		_mouseHeld = clicked;
		_fireHeld = fired;
		_clock += dt;
		while (_clock >= Step && Playing)
		{
			_clock -= Step;
			Simulate();
		}
	}

	private void Simulate()
	{
		if (_entryDelay > 0)
		{
			_entryDelay -= Step;
			_launch = false;
			if (_entryDelay <= 0)
			{
				if (_transition) StartWave();
				else _cue.Text = "";
			}
			return;
		}
		if (_launch) { Launch(); _launch = false; }
		if (_fired < WaveCount[_wave - 1] && (_schedule -= Step) <= 0)
		{
			Spawn();
			_schedule = _fired % 3 == 0 ? 1.13f : 0.15f;
		}
		foreach (var meteor in _meteors)
		{
			if (!meteor.Active) continue;
			meteor.Time += Step;
			float t = Math.Clamp(meteor.Time / meteor.Duration, 0, 1);
			Vector2 p = Vector2.Lerp(meteor.Start, new(DistrictX[meteor.District], Shore), t);
			p.X += MathF.Sin(t * MathF.PI) * meteor.Drift;
			Vector2 travel = p - meteor.Position;
			meteor.Position = p;
			meteor.Body.SetPosition(p);
			meteor.Tail.Transform.State = new()
			{
				Position = p - Vector2.Normalize(travel) * 19,
				Rotation = MathF.Atan2(travel.Y, travel.X) * 180 / MathF.PI - 90,
				Scale = Vector2.One
			};
			if (t < 1) continue;
			Deactivate(meteor);
			int district = meteor.District;
			if (_health[district] > 0)
			{
				_health[district]--;
				_damage++;
				_districts[district].SetColor(_health[district] == 0 ? new(0.27f, 0.22f, 0.22f) : Amber * (0.48f + _health[district] * 0.17f));
				Sound("Miss", 0.52f);
				Hud();
			}
		}
		if (Standing() == 0) { Finish("HARBOR OFFLINE"); return; }
		UpdatePayloads();
		foreach (var dome in _domes) UpdateDome(dome);
		if (_fired != WaveCount[_wave - 1] || _meteors.Any(meteor => meteor.Active)) return;
		if (_wave == 3) { Finish("HARBOR SECURED"); return; }
		foreach (var dome in _domes) { dome.Active = false; dome.Art.Entity.SetVisible(false); }
		foreach (var payload in _payloads) Hide(payload);
		_transition = true;
		_entryDelay = 1.2f;
		_cue.Text = "ARRAY RECHARGING";
		Sound("Clear");
	}

	private void Spawn()
	{
		Meteor meteor = _meteors.First(item => !item.Active);
		int index = _fired++;
		int group = index / 3, column = index % 3;
		meteor.District = (group + _wave - 1) % DistrictX.Length;
		float x = DistrictX[meteor.District] + (group % 2 == 0 ? 102 : -112) + (column - 1) * 25;
		meteor.Start = meteor.Position = new(x, 254 + column * 8);
		meteor.Time = 0;
		meteor.Duration = 5.8f - _wave * 0.53f - Mode * 0.54f + column * 0.08f;
		meteor.Drift = (group % 2 == 0 ? 1 : -1) * (30 + _wave * 11);
		meteor.Root.Transform.Position = meteor.Start;
		meteor.Root.SetEnabled(true);
		meteor.Body.SetPosition(meteor.Start);
		meteor.Tail.SetVisible(true);
		meteor.Active = true;
		_created++;
	}
	private static void Deactivate(Meteor meteor)
	{
		meteor.Active = false;
		meteor.Root.SetEnabled(false);
		meteor.Tail.SetVisible(false);
	}
	private void Launch()
	{
		if (_charges <= 0) { Sound("Miss", 0.24f); return; }
		var pulse = Array.Find(_payloads, payload => !payload.Active);
		if (pulse is null) return;
		pulse.Active = true;
		pulse.Origin = new(_aim.X < 0 ? -487 : 487, -200);
		pulse.Target = _aim;
		pulse.Time = 0;
		pulse.Duration = Math.Max(0.18f, Vector2.Distance(pulse.Origin, _aim) / 810);
		pulse.Orb.SetVisible(true);
		pulse.Trace.SetVisible(true);
		_charges--;
		Sound("Tap");
		Hud();
	}
	private void UpdatePayloads()
	{
		foreach (var pulse in _payloads)
		{
			if (!pulse.Active) continue;
			pulse.Time += Step;
			Vector2 p = Vector2.Lerp(pulse.Origin, pulse.Target, Math.Min(1, pulse.Time / pulse.Duration));
			pulse.Orb.Transform.Position = p;
			Vector2 travel = p - pulse.Origin;
			pulse.Trace.Transform.State = new()
			{
				Position = (p + pulse.Origin) * 0.5f,
				Rotation = MathF.Atan2(travel.Y, travel.X) * 180 / MathF.PI - 90,
				Scale = new(1, Math.Max(1, travel.Length()))
			};
			if (pulse.Time < pulse.Duration) continue;
			Open(pulse.Target, false);
			Hide(pulse);
		}
	}
	private static void Hide(Payload pulse)
	{
		pulse.Active = false;
		pulse.Orb.SetVisible(false);
		pulse.Trace.SetVisible(false);
	}
	private void Open(Vector2 position, bool child)
	{
		Dome? dome = Array.Find(_domes, item => !item.Active);
		if (dome is null) return;
		dome.Active = true; dome.Child = child; dome.Position = position; dome.Age = 0;
		dome.Art.Entity.Transform.Position = position;
		dome.Art.SetRegion(Vector2.Zero, Vector2.One, new(2));
		dome.Art.SetColor(child ? Chain : Accent);
		dome.Art.Entity.SetVisible(true);
		if (!child) Sound("Hit", 0.45f);
	}
	private void UpdateDome(Dome dome)
	{
		if (!dome.Active) return;
		dome.Age += Step;
		float lifespan = dome.Child ? 0.82f : 1.24f;
		if (dome.Age >= lifespan)
		{
			dome.Active = false;
			dome.Art.Entity.SetVisible(false);
			return;
		}
		dome.Radius = Math.Max(1, (dome.Child ? 63 : 91) * Math.Clamp(dome.Age / 0.48f, 0, 1) *
			Math.Clamp((lifespan - dome.Age) / 0.27f, 0, 1));
		dome.Art.SetRegion(Vector2.Zero, Vector2.One, new(dome.Radius * 2));
		_nativeQueries++;
		int count = World.OverlapCircle(dome.Position, dome.Radius, _hitBuffer, layers: Fragments);
		for (int i = 0; i < Math.Min(count, _hitBuffer.Length); i++)
		{
			if (!_byEntity.TryGetValue(_hitBuffer[i], out var meteor) || !meteor.Active) continue;
			Deactivate(meteor);
			_intercepts++;
			if (dome.Child) _chains++;
			_score += dome.Child ? 175 : 100;
			Open(meteor.Position, true);
			Sound("Break", 0.42f, dome.Child ? 1.28f : 1);
			Hud();
		}
	}

	private int Standing() => (_health[0] > 0 ? 1 : 0) + (_health[1] > 0 ? 1 : 0) + (_health[2] > 0 ? 1 : 0);
	private void Hud()
	{
		Status(0, $"SQUALL {_wave} / 3   CHG {_charges}");
		Status(1, $"DEFLECT {_score:00000}");
		Status(2, $"DISTRICTS   {_health[0]} / {_health[1]} / {_health[2]}");
	}
	protected override object Snapshot() => new
	{
		Wave = _wave, Charges = _charges, Intercepts = _intercepts, Chains = _chains, Damage = _damage, NativeQueries = _nativeQueries,
		Spawned = _created, Score = _score, Districts = Standing(), AimX = _aim.X, AimY = _aim.Y, Input = _decisionSource,
		Ready = _entryDelay <= 0,
		Meteors = _meteors.Where(m => m.Active).Select(m => new { X = m.Position.X, Y = m.Position.Y, Tx = DistrictX[m.District], Remaining = m.Duration - m.Time }).ToArray()
	};
}
