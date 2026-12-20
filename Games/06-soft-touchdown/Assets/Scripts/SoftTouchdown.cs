using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class SoftTouchdown : ArcadeGame
{
	private const float Deck = -220, Radius = 18, Step = 1f / 60;
	private static readonly float[] PadX = [-246, 188, -115];
	private static readonly float[] PadWidth = [192, 152, 117];
	private static readonly float[] Offset = [0, -86, 106];
	private static readonly string[] Site = ["VESPER SHELF", "WIND STATION", "RADIO RIDGE"];
	private static readonly Vector3 Rock = new(0.18f, 0.30f, 0.42f);
	private Entity _bodyEntity, _ship, _plume, _pad, _fuelBar;
	private RigidBody2D _body = null!, _padBody = null!;
	private BoxCollider2D _padShape = null!;
	private TextRenderer _cue = null!;
	private Vector2 _entry, _velocity, _contactPosition;
	private float _angle, _fuel, _fuelMax, _forceClock, _hudClock;
	private int _site, _hulls, _landings, _crashes, _burnSteps, _brakes;
	private bool _descending, _usedBrake, _contact, _onPad;
	protected override string Title => "Soft Touchdown";
	protected override string Subtitle => "VESPER SURVEY SERVICE";
	protected override string Brief => "DELIVER THREE BEACONS / WATCH YOUR DESCENT";
	protected override string Controls => "A / D TILT    W / SPACE THRUST    X BRAKE    ENTER DEPLOY";
	protected override string[] Modes => ["SURVEY / 3 HULLS", "EXPEDITION / 2 HULLS"];
	protected override Vector3 Accent => new(1f, 0.69f, 0.42f);
	protected override Vector3 Secondary => new(0.56f, 0.85f, 1);
	private float Gravity => Mode == 0 ? 210 : 255;
	private float SafeSpeed => Mode == 0 ? 105 : 82;

	protected override void Build()
	{
		var world = World;
		world.Gravity = new(0, -Gravity / 100);
		var ground = Rect("Basalt crust", 0, -251, 1140, 64, Rock, 2).Entity;
		Box(ground, new(1140, 64), BodyType.Static);
		for (int i = 0; i < 16; i++)
			Rect("Stratum", i * 72 - 540, -261 + i % 3 * 11, 57, 2, Rock * 0.62f, 4);
		Ridge(-492, -218, 133, 75, 16);
		Ridge(413, -228, 158, 87, -17);
		Ridge(29, -247, 122, 55, -9);
		var pad = Sprite("Beacon platform", "Art/Piece3.png", new(PadX[0], Deck), new(PadWidth[0], 31), 6, Accent);
		_pad = pad.Entity;
		_padBody = Box(_pad, new(PadWidth[0], 17), BodyType.Static);
		_padShape = _pad.GetComponent<BoxCollider2D>()!;
		_bodyEntity = World.CreateEntity("Lander physics");
		_body = Ball(_bodyEntity, Radius, 0);
		_bodyEntity.AddBehaviour<Impact>().Began = other =>
		{
			if (!_descending || _contact) return;
			_contact = true;
			_onPad = other == _pad;
			_contactPosition = _bodyEntity.Transform.Position;
		};
		_ship = Sprite("Vesper courier", "Art/Piece1.png", Vector2.Zero, new(54), 15, Paper).Entity;
		_plume = Sprite("Exhaust glass", "Art/Piece2.png", Vector2.Zero, new(21, 38), 14, Accent).Entity;
		Rect("Fuel trough", 396, 269, 200, 9, Rock, 5);
		_fuelBar = Rect("Fuel level", 396, 269, 200, 7, Secondary, 6).Entity;
		_cue = Label("Approach clearance", "", 0, 222, 18, Accent);
		_hulls = Mode == 0 ? 3 : 2;
		ResetApproach();
	}

	private void Ridge(float x, float y, float width, float height, float angle)
	{
		var entity = Rect("Tilted basalt", x, y, width, height, Rock * 0.75f, 3).Entity;
		entity.Transform.Rotation = angle;
		Box(entity, new(width, height), BodyType.Static);
	}

	private void ResetApproach()
	{
		_fuelMax = Mode == 0 ? 9.5f : 7.2f;
		_fuel = _fuelMax;
		_angle = 0;
		_body.LinearVelocity = Vector2.Zero;
		_entry = new(PadX[_site] + Offset[_site], 144 + 16 * _site);
		_body.SetPosition(_entry);
		_bodyEntity.Transform.Position = _entry;
		_velocity = Vector2.Zero;
		_descending = _usedBrake = _contact = false;
		_forceClock = 0;
		_padBody.SetPosition(new(PadX[_site], Deck));
		_pad.Transform.Position = new(PadX[_site], Deck);
		_pad.GetComponent<SpriteRenderer>()!.SetRegion(Vector2.Zero, Vector2.One, new(PadWidth[_site], 31));
		_padShape.Configure(new(PadWidth[_site], 17), friction: 0.2f);
		_padShape.RefreshShape();
		_cue.Text = Site[_site] + " / ENTER TO DEPLOY";
		Place(_entry, false);
		Hud();
	}

	protected override void Tick(float dt)
	{
		if (_contact) { ResolveContact(); return; }
		if (!_descending)
		{
			_body.SetPosition(_entry);
			_body.LinearVelocity = Vector2.Zero;
			if (!Serve) return;
			_descending = true;
			_cue.Text = "";
			Sound("Start", 0.5f);
		}
		Vector2 p = _bodyEntity.Transform.Position;
		if (MathF.Abs(p.X) > 615 || p.Y > 350 || p.Y < -303) { Crash(); return; }
		float input = Math.Clamp(Axis(1, 0) + Axis(5, 4), -1, 1);
		_angle = Math.Clamp(_angle + input * 91 * dt, -77, 77);
		float rad = _angle * MathF.PI / 180;
		Vector2 up = new(-MathF.Sin(rad), MathF.Cos(rad));
		bool firing = (Held(2) > 0 || Held(6) > 0 || Fire) && _fuel > 0;
		_forceClock += dt;
		int steps = (int)(_forceClock / Step);
		if (steps > 0)
		{
			_forceClock -= steps * Step;
			float wind = _site == 0 ? 0 : MathF.Sin(p.Y * 0.017f) * (15 + 9 * _site);
			Vector2 force = _body.Mass * new Vector2(wind, 0);
			if (firing)
			{
				force += up * (_body.Mass * 495);
				_fuel = Math.Max(0, _fuel - steps * Step);
				_burnSteps += steps;
			}
			if (force != Vector2.Zero)
			{
				_body.ApplyForce(force);
				if (steps > 1) _body.ApplyImpulse(force * ((steps - 1) * Step));
			}
		}
		if (!_usedBrake && _fuel >= 1.45f && Input.GetKey(88))
		{
			_usedBrake = true;
			_fuel -= 1.45f;
			_brakes++;
			Vector2 velocity = _body.LinearVelocity;
			_body.ApplyImpulse(new Vector2(-velocity.X * 0.64f, Math.Clamp(-velocity.Y * 0.41f, 0, 102)) * _body.Mass);
			Sound("Hit", 0.52f);
		}
		_velocity = _body.LinearVelocity;
		Place(p, firing);
		if ((_hudClock += dt) < 0.09f) return;
		_hudClock = 0;
		Hud();
	}

	private void Place(Vector2 p, bool firing)
	{
		float rad = _angle * MathF.PI / 180;
		_ship.Transform.State = new() { Position = p, Rotation = _angle, Scale = Vector2.One };
		_plume.SetVisible(firing);
		if (firing) _plume.Transform.State = new()
		{
			Position = p + new Vector2(MathF.Sin(rad), -MathF.Cos(rad)) * 36,
			Rotation = _angle,
			Scale = new(1, 0.87f + MathF.Abs(MathF.Sin(_burnSteps * 0.56f)) * 0.34f)
		};
	}

	private void ResolveContact()
	{
		bool safe = _onPad && _contactPosition.Y > Deck + 10 && MathF.Abs(_contactPosition.X - PadX[_site]) < PadWidth[_site] / 2 - 10 &&
			MathF.Abs(_angle) <= (Mode == 0 ? 17 : 12) && MathF.Abs(_velocity.X) <= 48 && _velocity.Y >= -SafeSpeed;
		if (!safe) { Crash(); return; }
		_landings++;
		Sound("Clear");
		if (_site == Site.Length - 1) { Finish("BEACONS DELIVERED"); return; }
		_site++;
		ResetApproach();
	}

	private void Crash()
	{
		_crashes++;
		_hulls--;
		Sound("Miss");
		if (_hulls == 0) { Hud(); Finish("LANDER LOST"); return; }
		ResetApproach();
		_cue.Text = "APPROACH FAILED / ENTER TO RETRY";
	}

	private void Hud()
	{
		Status(0, $"SITE {_site + 1} / 3   HULLS {_hulls}");
		Status(1, $"DX {_velocity.X:0}   DY {_velocity.Y:0} / {SafeSpeed:0}");
		Status(2, $"FUEL {_fuel / _fuelMax:p0}   TILT {_angle:0}");
		float fraction = Math.Max(0.001f, _fuel / _fuelMax);
		_fuelBar.Transform.State = new() { Position = new(296 + 100 * fraction, 269), Scale = new(fraction, 1) };
	}
	protected override object Snapshot()
	{
		Vector2 p = _bodyEntity.Transform.Position;
		return new { Site = _site + 1, X = p.X, Y = p.Y, Vx = _velocity.X, Vy = _velocity.Y, Pad = PadX[_site], Angle = _angle,
			Fuel = _fuel, Hulls = _hulls, Descending = _descending, Landings = _landings, Crashes = _crashes, Burns = _burnSteps, Brakes = _brakes };
	}
}
