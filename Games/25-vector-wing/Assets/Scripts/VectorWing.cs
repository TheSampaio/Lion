using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class VectorWing : TierThreeGame
{
	private readonly Fighter[] _flight = new Fighter[22];
	private readonly Pulse[] _pulses = new Pulse[55];
	private readonly Entity[] _far = new Entity[3], _near = new Entity[3], _options = new Entity[2];
	private readonly Vector2[] _trail = new Vector2[65];
	private readonly SpriteRenderer[] _bar = new SpriteRenderer[5];
	private readonly ParallaxLayer _high = new(new(0, 125), new(0.17f, 0));
	private readonly ParallaxLayer _low = new(new(0, -182), new(0.58f, 0));
	private Entity _camera, _ship, _pod;
	private SpriteRenderer _boss = null!;
	private Vector2 _flightPosition = new(-363, 0), _podPosition, _bossPosition;
	private int _span, _hull, _kills, _charges, _slot, _speed, _spread, _shields, _followers, _tick, _spawned, _bossHealth, _shots, _upgrades, _pickups;
	private float _scroll, _time, _spawn, _shot, _enemyShot, _grace;
	private bool _podActive, _bossActive;
	private sealed class Fighter(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Position;
		public float Phase;
		public bool Active;
	}
	private sealed class Pulse(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Position, Speed;
		public float Age;
		public bool Friendly;
	}

	protected override string Title => "Vector Wing";
	protected override string Subtitle => "DAWN BELT INTERCEPTION";
	protected override string Brief => "SALVAGE CELLS / EQUIP UPGRADES / BREAK THE CORE";
	protected override string Controls => "WASD STEER   SPACE FIRE   X EQUIP LIT MODULE";
	protected override string[] Modes => ["ESCORT / 6 HULL", "HOT CORRIDOR / 4 HULL"];
	protected override Vector3 Accent => new(1, 0.63f, 0.59f);
	protected override Vector3 Secondary => new(0.50f, 0.96f, 0.94f);

	protected override void Build()
	{
		_camera = AttachInterfaceToCamera();
		for (int i = 0; i < 3; i++)
		{
			_far[i] = Sprite("Far belt", "Art/Skyline.png", Vector2.Zero, new(1024, 235), -55, Secondary * 0.40f).Entity;
			_near[i] = Sprite("Near belt", "Art/Skyline.png", Vector2.Zero, new(1024, 218), -42, Accent * 0.61f).Entity;
		}
		_ship = Piece("Dawn intercept craft", 1, Vector2.Zero, new(57, 46), Paper, 21).Entity;
		_pod = Piece("Charge cell", 0, Vector2.Zero, new(26), Accent, 14).Entity;
		for (int i = 0; i < _options.Length; i++)
			_options[i] = Piece("Trailing option", 0, Vector2.Zero, new(18), Secondary, 17).Entity;
		for (int i = 0; i < _bar.Length; i++)
		{
			_bar[i] = Rect("Upgrade meter slot", (i - 2) * 134, -262, 129, 28, Secondary, 30);
			_bar[i].Entity.SetParent(_camera, false);
			string[] names = ["SPEED", "FAN", "OPTION", "WARD", "REPAIR"];
			var title = Label("Module", names[i], (i - 2) * 134, -262, 13, Paper);
			title.Entity.SetParent(_camera, false);
		}
		for (int i = 0; i < _flight.Length; i++)
		{
			var art = Piece("Belt interceptor", 3, Vector2.Zero, new(48, 40), Accent, 16);
			art.FlipX = true; art.Entity.SetVisible(false); _flight[i] = new(art);
		}
		for (int i = 0; i < _pulses.Length; i++)
		{
			var art = Rect("Belt pulse", 0, 0, 16, 5, Secondary, 13);
			art.Entity.SetVisible(false);
			_pulses[i] = new(art);
		}
		_boss = Piece("Belt core", 3, Vector2.Zero, new(242, 217), Accent, 18);
		_boss.Entity.SetVisible(false);
		_hull = Mode == 0 ? 6 : 4;
		NextSpan();
	}

	private void NextSpan()
	{
		_span++; _time = 0; _spawn = 0.10f; _enemyShot = 1.3f; _bossActive = false; _grace = 1;
		_boss.Entity.SetVisible(false);
		foreach (var foe in _flight) { foe.Active = false; foe.Art.Entity.SetVisible(false); }
		foreach (var pulse in _pulses) { pulse.Age = 0; pulse.Art.Entity.SetVisible(false); }
		_podPosition = new(_scroll - 65, 0); _podActive = true; _pod.SetVisible(true);
		Array.Fill(_trail, _flightPosition);
	}
	protected override void Simulate()
	{
		_time += Step; _tick++; _grace -= Step;
		_scroll += (141 + _span * 15) * Step;
		Vector2 camera = new(_scroll, 0);
		_camera.Transform.Position = camera;
		PutStrip(_far, _high, camera); PutStrip(_near, _low, camera);
		_flightPosition = Vector2.Clamp(_flightPosition + Unit(Drive()) * ((246 + _speed * 43) * Step), new(-533, -214), new(450, 220));
		Vector2 shipPoint = camera + _flightPosition;
		_ship.Transform.Position = shipPoint;
		_trail[_tick % _trail.Length] = _flightPosition;
		for (int i = 0; i < _options.Length; i++)
		{
			_options[i].SetVisible(i < _followers);
			_options[i].Transform.Position = camera + _trail[(_tick + _trail.Length - (i + 1) * 14) % _trail.Length] + new Vector2(-32 - i * 12, 0);
		}
		if (_podActive)
		{
			_pod.Transform.Position = _podPosition;
			if (Near(shipPoint, _podPosition, 43))
			{
				_podActive = false; _pod.SetVisible(false); _charges++; _pickups++;
				_slot = (_slot + 1) % 5; Sound("Hit");
			}
		}
		if (Edge(88) && _charges > 0)
		{
			switch ((_slot + 4) % 5)
			{
				case 0: _speed = Math.Min(3, _speed + 1); break;
				case 1: _spread = 1; break;
				case 2: _followers = Math.Min(2, _followers + 1); break;
				case 3: _shields = 3; break;
				case 4: _hull = Math.Min(9, _hull + 2); break;
			}
			_charges = 0; _slot = 0; _upgrades++; Sound("Clear");
		}
		if ((_shot -= Step) <= 0 && Fire)
		{
			_shot = 0.142f; _shots++;
			SpawnPulse(shipPoint + new Vector2(24, 0), new(805, 0), true);
			if (_spread > 0)
			{
				SpawnPulse(shipPoint, new(720, 155), true);
				SpawnPulse(shipPoint, new(720, -155), true);
			}
			for (int i = 0; i < _followers; i++) SpawnPulse(_options[i].Transform.Position, new(805, 0), true);
			Sound("Tap", 0.16f);
		}
		if (!_bossActive && _time >= 19)
		{
			_bossActive = true; _bossHealth = 18 + _span * 9;
			_boss.Entity.SetVisible(true); Sound("Start");
		}
		if (!_bossActive && (_spawn -= Step) <= 0)
		{
			_spawn = Mode == 0 ? 0.68f : 0.49f;
			foreach (var fighter in _flight)
			{
				if (fighter.Active) continue;
				fighter.Position = new(_scroll + 620, _spawned == 0 ? 4 : (_spawned % 5 - 2) * 76);
				fighter.Phase = _spawned * 1.91f;
				fighter.Active = true; _spawned++; fighter.Art.Entity.SetVisible(true); break;
			}
		}
		_enemyShot -= Step;
		foreach (var fighter in _flight)
		{
			if (!fighter.Active) continue;
			fighter.Phase += Step * 2.4f;
			fighter.Position += new Vector2(-118 * Step, MathF.Sin(fighter.Phase) * 60 * Step);
			fighter.Art.Entity.Transform.Position = fighter.Position;
			if (fighter.Position.X < _scroll - 650) { fighter.Active = false; fighter.Art.Entity.SetVisible(false); continue; }
			if (Near(fighter.Position, shipPoint, 32)) Damage();
			if (_enemyShot <= 0 && fighter.Position.X > shipPoint.X + 115)
			{
				SpawnPulse(fighter.Position, Unit(shipPoint - fighter.Position) * 355, false);
				_enemyShot = 0.46f;
			}
		}
		if (_bossActive)
		{
			_bossPosition = camera + new Vector2(435, MathF.Sin(_time * 1.6f) * 107);
			_boss.Entity.Transform.Position = _bossPosition;
			if (_enemyShot <= 0)
			{
				for (int i = -2; i <= 2; i++) SpawnPulse(_bossPosition, new(-400, i * 119), false);
				_enemyShot = 0.72f;
			}
		}
		foreach (var pulse in _pulses) AdvancePulse(pulse, shipPoint);
		if (_bossActive && _bossHealth <= 0)
		{
			if (_span == 3) Finish("DAWN BELT LIBERATED");
			else { Sound("Clear"); NextSpan(); }
		}
		for (int i = 0; i < _bar.Length; i++)
			_bar[i].SetColor(_charges > 0 && i == (_slot + 4) % 5 ? Accent * 0.69f : Secondary * 0.28f);
		Status(0, $"BELT {_span} / 3   HULL {_hull}");
		Status(1, $"HITS {_kills:000}   WARD {_shields}");
		Status(2, _bossActive ? $"CORE {_bossHealth:00}" : $"MODULE {_slot}   FLIGHT {(int)_time:00}");
	}
	private static void PutStrip(Entity[] strips, ParallaxLayer layer, Vector2 camera)
	{
		Vector2 point = layer.RepeatX(camera, 1024);
		for (int i = 0; i < strips.Length; i++) strips[i].Transform.Position = point + new Vector2((i - 1) * 1024, 0);
	}
	private void SpawnPulse(Vector2 position, Vector2 speed, bool friendly)
	{
		foreach (var pulse in _pulses)
		{
			if (pulse.Age > 0) continue;
			pulse.Position = position; pulse.Speed = speed; pulse.Age = 2.35f; pulse.Friendly = friendly;
			pulse.Art.SetColor(friendly ? Secondary : Accent);
			pulse.Art.Entity.SetVisible(true);
			return;
		}
	}
	private void AdvancePulse(Pulse pulse, Vector2 ship)
	{
		if (pulse.Age <= 0) return;
		pulse.Age -= Step; pulse.Position += pulse.Speed * Step;
		if (pulse.Friendly)
		{
			if (_bossActive && Near(pulse.Position, _bossPosition, 83)) { _bossHealth--; pulse.Age = 0; }
			if (pulse.Age > 0)
				foreach (var fighter in _flight)
				{
					if (!fighter.Active || !Near(pulse.Position, fighter.Position, 29)) continue;
					fighter.Active = false; fighter.Art.Entity.SetVisible(false); pulse.Age = 0; _kills++; Sound("Break", 0.35f);
					if (_kills % 3 == 0 && !_podActive) { _podPosition = fighter.Position; _podActive = true; _pod.SetVisible(true); }
					break;
				}
		}
		else if (Near(pulse.Position, ship, 24)) { Damage(); pulse.Age = 0; }
		pulse.Art.Entity.SetVisible(pulse.Age > 0);
		pulse.Art.Entity.Transform.Position = pulse.Position;
	}
	private void Damage()
	{
		if (_grace > 0) return;
		_grace = 1.35f;
		if (_shields > 0) _shields--; else _hull--;
		Sound("Miss");
		if (_hull <= 0) Finish("INTERCEPTOR LOST");
	}
	protected override object Snapshot() => new { Span = _span, Scroll = _scroll, Spawns = _spawned, Shots = _shots, Pickups = _pickups, Upgrades = _upgrades, Hits = _kills, Far = _far[1].Transform.Position.X, Near = _near[1].Transform.Position.X };
}
