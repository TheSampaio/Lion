using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class VelocityHog : TierFourGame
{
	private static readonly Vector2[] Knots =
	[
		new(-570,-195),new(-333,-195),new(-106,-133),new(128,-189),new(339,-203),new(590,-162),new(907,-190),
		new(1240,-190),new(1432,-122),new(1669,-201),new(1900,-176),new(2154,-99),new(2400,-197),new(2750,-197)
	];
	private sealed class Token(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 At, Speed;
		public float Life;
		public bool Available;
	}
	private readonly Token[] _rings = new Token[58], _scatter = new Token[24];
	private readonly Entity[] _rivals = new Entity[12], _springs = new Entity[4];
	private readonly Vector2[] _springPoints = new Vector2[4];
	private readonly Vector2[] _enemy = new Vector2[12];
	private readonly bool[] _active = new bool[12];
	private SpriteRenderer _hog = null!;
	private Entity _camera;
	private Vector2 _foot, _velocity;
	private float _race, _safe, _loopAngle, _loopSpeed, _look, _topSpeed;
	private bool _grounded, _loop, _loopLeft;
	private int _run, _pips, _lives, _jumps, _banks, _bounces, _loops, _lost, _taken;

	protected override string Title => "Velocity Hog";
	protected override string Subtitle => "TURBINE COAST CUP";
	protected override string Brief => "KEEP MOMENTUM / RIDE THE LOOP / CROSS THE COAST RELAYS";
	protected override string Controls => "A / D RUN   SPACE LEAP   Z ROLL   KEEP SPEED THROUGH THE LOOP";
	protected override string[] Modes => ["COAST TOUR", "TIME PRESSURE"];
	protected override Vector3 Accent => new(1, 0.85f, 0.49f);
	protected override Vector3 Secondary => new(0.44f, 0.95f, 0.81f);

	protected override void Build()
	{
		_camera = AttachInterfaceToCamera();
		for (int i = 0; i + 1 < Knots.Length; i++)
		{
			Vector2 a = Knots[i], b = Knots[i + 1], delta = b - a;
			float angle = MathF.Atan2(delta.Y, delta.X) * 180 / MathF.PI;
			var band = Piece("Turbine basalt track", 2, (a + b) / 2 - new Vector2(0, 33), new(delta.Length() + 15, 67), Secondary * 0.57f, 5);
			band.Entity.Transform.Rotation = angle;
			var cap = Rect("Track grip strip", (a.X + b.X) / 2, (a.Y + b.Y) / 2 - 2, delta.Length() + 2, 6, Secondary * 0.80f, 7);
			cap.Entity.Transform.Rotation = angle;
		}
		for (int i = 0; i < 52; i++)
		{
			float angle = i * MathF.Tau / 52;
			Vector2 p = LoopPoint(angle);
			var ring = Rect("Loop segment", p.X, p.Y - 4, 22, 11, Secondary * (i % 3 == 0 ? 0.81f : 0.55f), 6);
			ring.Entity.Transform.Rotation = angle * 180 / MathF.PI;
		}
		for (int i = 0; i < 24; i++)
		{
			float x = -520 + i * 138;
			Rect("Ocean turbine", x, -25, 8, 259, Secondary * 0.20f, 0);
			var sail = Rect("Turbine sail", x, 108, 96, 5, Accent * 0.27f, 0);
			sail.Entity.Transform.Rotation = 26 + i % 3 * 38;
		}
		_hog = Piece("Turbine boar", 1, Vector2.Zero, new(54, 46), Paper, 22);
		for (int i = 0; i < _rings.Length; i++) _rings[i] = new(Piece("Brass turbine token", 0, Vector2.Zero, new(21), Accent, 11));
		for (int i = 0; i < _scatter.Length; i++) _scatter[i] = new(Piece("Dropped token", 0, Vector2.Zero, new(16), Accent, 14));
		for (int i = 0; i < _rivals.Length; i++) _rivals[i] = Piece("Track drone", 3, Vector2.Zero, new(43), new(1, 0.56f, 0.48f), 15).Entity;
		for (int i = 0; i < _springs.Length; i++) _springs[i] = Piece("Wind spring", 2, Vector2.Zero, new(46, 29), Accent, 12).Entity;
		Rect("Coast relay mast", 2545, -108, 12, 176, Accent, 11);
		Piece("Coast relay pennant", 2, new(2574,-28), new(58, 28), Secondary, 11);
		_lives = Mode == 0 ? 6 : 4;
		NewTrack();
	}

	private void NewTrack()
	{
		_run++; _race = Mode == 0 ? 93 : 62; _pips = 0;
		ResetRider();
		for (int i = 0; i < _rings.Length; i++)
		{
			float x = -248 + i * 46;
			float y = Ground(x, out _) + ((i / 5) % 3 == 2 ? 79 : 43) + MathF.Sin(i * 0.46f) * 15;
			_rings[i].At = new(x, y); _rings[i].Available = true; _rings[i].Art.Entity.SetVisible(true);
			_rings[i].Art.Entity.Transform.Position = _rings[i].At;
		}
		foreach (var drop in _scatter) { drop.Life = 0; drop.Art.Entity.SetVisible(false); }
		for (int i = 0; i < _rivals.Length; i++)
		{
			float x = 339 + i * 173 + _run * 12;
			_enemy[i] = new(x, Ground(x, out _) + 22 + i % 4 * 5);
			_active[i] = true; _rivals[i].SetVisible(true);
		}
		for (int i = 0; i < _springs.Length; i++)
		{
			float x = 260 + i * 557 + _run * 11;
			_springPoints[i] = new(x, Ground(x, out _) + 12);
			_springs[i].Transform.Position = _springPoints[i];
		}
	}
	private void ResetRider()
	{
		_foot = new(-401, -195); _velocity = Vector2.Zero; _look = 181;
		_grounded = true; _loop = false; _loopLeft = false; _safe = 1.22f;
	}
	private static float Ground(float x, out float slope)
	{
		for (int i = 0; i + 1 < Knots.Length; i++)
		{
			if (x > Knots[i + 1].X) continue;
			var a = Knots[i]; var d = Knots[i + 1] - a;
			slope = d.Y / d.X;
			return a.Y + (x - a.X) * slope;
		}
		slope = 0;
		return Knots[^1].Y;
	}
	private static Vector2 LoopPoint(float angle) => new(906 + MathF.Sin(angle) * 138, -189 + (1 - MathF.Cos(angle)) * 138);
	protected override void Simulate()
	{
		_race -= Step; _safe -= Step;
		float x = Drive().X;
		bool rolling = Key(90);
		float slope = 0;
		Vector2 old = _foot;
		if (_loop)
		{
			_loopAngle += _loopSpeed * Step / 138;
			if (_loopAngle >= MathF.Tau)
			{
				_loop = false; _loopLeft = true; _loops++; _foot = LoopPoint(0) + new Vector2(26, 1);
				_velocity = new(_loopSpeed, 0); _grounded = true; Sound("Clear", 0.41f);
			}
			else _foot = LoopPoint(_loopAngle);
		}
		else
		{
			Ground(_foot.X, out slope);
			float friction = x == 0 ? (_grounded ? 272 : 112) : _grounded ? 1350 : 789;
			_velocity.X = MoveTowards(_velocity.X, x * (rolling ? 728 : 552), friction * Step);
			if (_grounded) _velocity.X -= slope * 490 * Step;
			if (Edge(32) && _grounded) { _jumps++; _grounded = false; _velocity.Y = 532; Sound("Tap"); }
			_foot.X = Math.Clamp(_foot.X + _velocity.X * Step, -526, 2694);
			float floor = Ground(_foot.X, out slope);
			if (_grounded)
			{
				_foot.Y = floor; _velocity.Y = 0;
				if (MathF.Abs(slope) > 0.13f && Math.Abs(_velocity.X) > 105) _banks++;
			}
			else
			{
				_velocity.Y -= 945 * Step; _foot.Y += _velocity.Y * Step;
				if (_velocity.Y <= 0 && _foot.Y <= floor) { _foot.Y = floor; _velocity.Y = 0; _grounded = true; }
			}
			if (!_loopLeft && _grounded && old.X < 902 && _foot.X >= 902 && _velocity.X >= 331)
			{
				_loop = true; _loopAngle = 0; _loopSpeed = Math.Max(408, _velocity.X); Sound("Start");
			}
			for (int i = 0; i < _springPoints.Length; i++)
			{
				if (!_grounded || !SweptNear(old, _foot, _springPoints[i], 27)) continue;
				_grounded = false; _velocity.Y = 672; _velocity.X *= 1.07f; _bounces++; Sound("Hit"); break;
			}
		}
		_topSpeed = Math.Max(_topSpeed, MathF.Abs(_velocity.X));
		Vector2 body = _foot + new Vector2(0, 24);
		_hog.Entity.Transform.State = new() { Position = body, Rotation = _loop ? _loopAngle * 180 / MathF.PI : _grounded ? MathF.Atan(slope) * 180 / MathF.PI : 0, Scale = rolling ? new(0.94f, 0.72f) : Vector2.One };
		_hog.FlipX = _velocity.X < -10;
		_look = MoveTowards(_look, 215 + _velocity.X * 0.31f, 650 * Step);
		_camera.Transform.Position = new(Math.Clamp(_foot.X + _look, 0, 2140), _loop ? Math.Clamp(_foot.Y * 0.35f, 0, 46) : 0);
		foreach (var ring in _rings)
		{
			if (!ring.Available || !SweptNear(old + new Vector2(0,24), body, ring.At, 31)) continue;
			ring.Available = false; ring.Art.Entity.SetVisible(false); _pips++; _taken++; Sound("Tap", 0.19f);
		}
		for (int i = 0; i < _rivals.Length; i++)
		{
			if (!_active[i]) continue;
			var point = _enemy[i] + new Vector2(MathF.Sin(_race * 2.1f + i) * 41, 0);
			_rivals[i].Transform.Position = point;
			if (_loop || !SweptNear(old + new Vector2(0,24), body, point, 33)) continue;
			if (rolling || !_grounded && _velocity.Y < -20)
			{
				_active[i] = false; _rivals[i].SetVisible(false); _grounded = false; _velocity.Y = 300; Sound("Break");
			}
			else if (_safe <= 0) Spill();
		}
		foreach (var drop in _scatter)
		{
			if (drop.Life <= 0) continue;
			drop.Life -= Step; drop.Speed.Y -= 700 * Step; drop.At += drop.Speed * Step;
			float roof = Ground(drop.At.X, out _) + 9;
			if (drop.At.Y < roof) { drop.At.Y = roof; drop.Speed.Y *= -0.53f; }
			if (_safe <= 0 && Near(drop.At, body, 28)) { drop.Life = 0; _pips++; Sound("Tap", 0.23f); }
			drop.Art.Entity.SetVisible(drop.Life > 0); drop.Art.Entity.Transform.Position = drop.At;
		}
		if (_race <= 0) { _lives--; if (_lives <= 0) Finish("TURBINE CUP LOST"); else { ResetRider(); _race = Mode == 0 ? 93 : 62; } }
		if (_foot.X > 2550)
		{
			if (_run == 3) Finish("COAST CUP WON"); else { Sound("Clear"); NewTrack(); }
		}
		Status(0, $"COAST {_run} / 3   CREW {_lives}");
		Status(1, $"TOKENS {_pips:00}   SPEED {MathF.Abs(_velocity.X):000}");
		Status(2, _loop ? "TURBINE LOOP" : $"TIME {Math.Max(0,(int)Math.Ceiling(_race)):00}");
	}
	private void Spill()
	{
		_safe = 1.46f; Sound("Miss");
		if (_pips <= 0)
		{
			_lives--; if (_lives <= 0) Finish("TURBINE CUP LOST"); else ResetRider();
			return;
		}
		int count = Math.Min(_pips, _scatter.Length);
		_lost += _pips; _pips = 0; _velocity.X *= 0.56f;
		for (int i = 0; i < count; i++)
		{
			var drop = _scatter[i]; drop.Life = 4.08f; drop.At = _foot + new Vector2(0, 27);
			drop.Speed = new((i % 2 == 0 ? -1 : 1) * (64 + i * 14), 273 + i % 4 * 39);
			drop.Art.Entity.SetVisible(true);
		}
	}
	protected override object Snapshot() => new { Coast = _run, X = _foot.X, Speed = _topSpeed, Rings = _taken, Banks = _banks, Jumps = _jumps, Springs = _bounces, Loops = _loops, Lost = _lost };
}
