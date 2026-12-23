using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class PaddleDuel : ArcadeGame
{
	private const float Rail = 254, Gate = 567, PaddleLimit = 186, PaddleSpeed = 510;
	private const int Target = 11;
	private readonly int[] _score = new int[2];
	private readonly RigidBody2D[] _paddles = new RigidBody2D[2];
	private readonly Entity[] _pilots = new Entity[2];
	private readonly Entity[] _trail = new Entity[5];
	private Entity _puck;
	private RigidBody2D _ball = null!;
	private TextRenderer _serveLabel = null!;
	private float _wait, _pace;
	private int _toward, _rally, _returns, _rails;
	private Vector2 _pending;
	protected override string Title => "Paddle Duel";
	protected override string Subtitle => "MAGNETIC RAIL LEAGUE";
	protected override string Brief => "FIRST TO 11 / EACH RETURN RAISES THE PACE";
	protected override string Controls => Mode == 2 ? "W / S LEFT PILOT    UP / DOWN RIGHT PILOT" : "W / S MOVE";
	protected override string[] Modes => ["SOLO / ROOKIE", "SOLO / CIRCUIT", "LOCAL DUEL"];
	protected override Vector3 Accent => new(1, 0.66f, 0.31f);

	protected override void Build()
	{
		Rect("Left goal", -Gate, 0, 3, 507, Accent * 0.55f);
		Rect("Right goal", Gate, 0, 3, 507, Secondary * 0.55f);
		for (int y = -225; y <= 225; y += 30) Rect("Center markers", 0, y, 2, 15, Dim * 0.35f);
		for (int i = 0; i < 2; i++)
		{
			float side = i == 0 ? -1 : 1;
			var rail = Rect("Rebound rail", 0, side * (Rail + 7), 1140, 14, Dim * 0.45f).Entity;
			Box(rail, new(1140, 14), BodyType.Static, 1);
			var paddle = Sprite("Pilot " + (i + 1), "Art/Piece1.png", new(side * 520, 0), new(25, 136), 12, i == 0 ? Accent : Secondary);
			paddle.FlipY = i == 1;
			_pilots[i] = paddle.Entity;
			_paddles[i] = Box(paddle.Entity, new(24, 134), BodyType.Kinematic);
		}
		for (int i = 0; i < _trail.Length; i++)
			_trail[i] = Sprite("Puck wake", "Art/Piece0.png", Vector2.Zero, new(18 - i * 2), 4, Accent * (0.52f - i * 0.064f)).Entity;
		_puck = Sprite("Magnetic puck", "Art/Piece0.png", Vector2.Zero, new(26), 16, Paper).Entity;
		_ball = Ball(_puck, 12);
		_puck.AddBehaviour<Impact>().Began = Bounce;
		_serveLabel = Label("Serve cue", "", 0, -88, 18, Paper);
		RefreshScore();
		PrepareServe(1);
	}

	private void RefreshScore()
	{
		Status(0, $"AMBER  {_score[0]:00}");
		Status(1, "FIRST TO ELEVEN");
		Status(2, $"{(Mode == 2 ? "ICE" : "CPU")}  {_score[1]:00}");
	}

	private void PrepareServe(int toward)
	{
		_toward = toward;
		_rally = 0;
		_pending = Vector2.Zero;
		_pace = 630;
		_wait = 0.78f;
		_ball.SetPosition(Vector2.Zero);
		_ball.LinearVelocity = Vector2.Zero;
		_serveLabel.Text = toward > 0 ? "SERVE TO ICE >" : "< SERVE TO AMBER";
	}

	protected override void Tick(float dt)
	{
		Drive(0, Axis(3, 2) * PaddleSpeed, dt);
		if (Mode == 2) Drive(1, Axis(7, 6) * PaddleSpeed, dt);
		else
		{
			Vector2 p = _puck.Transform.Position;
			float target = _ball.LinearVelocity.X > 0 ? p.Y + MathF.Sin(p.X * 0.012f) * (Mode == 0 ? 92 : 45) : 0;
			Drive(1, Math.Clamp((target - _pilots[1].Transform.Position.Y) * 8, Mode == 0 ? -190 : -335, Mode == 0 ? 190 : 335), dt);
		}
		if (_wait > 0)
		{
			_wait -= dt;
			if (_wait <= 0)
			{
				int parity = (_score[0] + _score[1]) % 2 == 0 ? 1 : -1;
				_ball.LinearVelocity = Vector2.Normalize(new Vector2(_toward, parity * 0.36f)) * _pace;
				_serveLabel.Text = "";
				Sound("Tap", 0.55f);
			}
		}
		if (_pending != Vector2.Zero)
		{
			_ball.LinearVelocity = _pending;
			_pending = Vector2.Zero;
		}
		Vector2 position = _puck.Transform.Position;
		Vector2 velocity = _ball.LinearVelocity;
		for (int i = 0; i < _trail.Length; i++) _trail[i].Transform.Position = position - velocity * (i + 1) * 0.018f;
		if (MathF.Abs(position.X) <= Gate + 18) return;
		int winner = position.X > 0 ? 0 : 1;
		_score[winner]++;
		RefreshScore();
		if (_score[winner] == Target) Finish(winner == 0 ? "AMBER WINS" : Mode == 2 ? "ICE WINS" : "CPU WINS");
		else { Sound("Miss"); PrepareServe(winner == 0 ? 1 : -1); }
	}

	private void Drive(int side, float velocity, float dt)
	{
		float current = _pilots[side].Transform.Position.Y;
		float next = Math.Clamp(current + velocity * dt, -PaddleLimit, PaddleLimit);
		_paddles[side].LinearVelocity = new(0, (next - current) / Math.Max(0.0001f, dt));
	}

	private void Bounce(Entity other)
	{
		int pilot = other == _pilots[0] ? 0 : other == _pilots[1] ? 1 : -1;
		if (pilot < 0)
		{
			_rails++;
			Sound("Tap", 0.5f);
			return;
		}
		float offset = (_puck.Transform.Position.Y - _pilots[pilot].Transform.Position.Y) / 70;
		float angle = Math.Clamp(offset, -1, 1) * 0.94f;
		_pace = Math.Min(1160, _pace + 44);
		_pending = new Vector2(MathF.Cos(angle) * (pilot == 0 ? 1 : -1), MathF.Sin(angle)) * _pace;
		_returns++; _rally++;
		Sound("Hit", 0.7f, 1 + _rally * 0.035f);
	}

	protected override object Snapshot()
	{
		var p = _puck.Transform.Position;
		var v = _ball.LinearVelocity;
		return new { Amber = _score[0], Ice = _score[1], X = p.X, Y = p.Y, Vx = v.X, Vy = v.Y,
			Left = _pilots[0].Transform.Position.Y, Right = _pilots[1].Transform.Position.Y, Returns = _returns, Rails = _rails, Rally = _rally };
	}
}
