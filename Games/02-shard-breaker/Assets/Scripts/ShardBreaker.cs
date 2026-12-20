using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class ShardBreaker : ArcadeGame
{
	private const float PaddleY = -220, PaddleLimit = 493, WallX = 565;
	private static readonly string[][] Banks =
	[
		["...XXXX...", "..XXXXXX..", ".XXXXXXXX.", "XXXXXXXXXX"],
		["..X.XX.X..", ".XX.XX.XX.", "XXXXXXXXXX", "..XX..XX..", "...XXXX..."],
		["..XXXXXX..", ".XXX..XXX.", "XXX....XXX", "XXX....XXX", ".XXX..XXX.", "..XXXXXX.."]
	];
	private static readonly string[] BankNames = ["FOLDED VEIN", "FACET FAN", "HOLLOW CORE"];
	private static readonly Vector3[] Minerals = [new(1, 0.59f, 0.42f), new(1, 0.82f, 0.43f), new(0.99f, 0.43f, 0.60f)];
	private readonly Dictionary<Entity, Mineral> _minerals = [];
	private Entity _paddle, _sphere;
	private RigidBody2D _skiff = null!, _ball = null!;
	private TextRenderer _cue = null!;
	private int _bank, _cells, _points, _crushed, _begins, _ends, _returns;
	private float _pace, _serveLock, _paddleVelocity;
	private bool _flying, _advance;
	private Vector2 _nextVelocity;
	private sealed class Mineral(SpriteRenderer art, int hits)
	{
		internal readonly SpriteRenderer Art = art;
		internal int Hits = hits;
	}
	protected override string Title => "Shard Breaker";
	protected override string Subtitle => "DEEP FIELD SALVAGE";
	protected override string Brief => "THREE MINERAL BANKS / STRIKE FROM THE EDGE TO AIM";
	protected override string Controls => "A / D OR ARROWS MOVE    ENTER / SPACE LAUNCH";
	protected override string[] Modes => ["SURVEY / 5 CELLS", "DEEP CUT / 3 CELLS"];
	protected override Vector3 Accent => Minerals[0];
	protected override Vector3 Secondary => Minerals[1];
	private int Capacity => Mode == 0 ? 5 : 3;

	protected override void Build()
	{
		for (int i = -1; i <= 1; i += 2)
		{
			var side = Rect("Iron retaining wall", i * (WallX + 7), 10, 14, 518, Dim * 0.46f).Entity;
			Box(side, new(14, 518), BodyType.Static, 1);
		}
		var roof = Rect("Iron canopy", 0, 261, 1130, 14, Dim * 0.46f).Entity;
		Box(roof, new(1130, 14), BodyType.Static, 1);
		Rect("Loss boundary", 0, -270, 1130, 3, Accent * 0.44f);
		_paddle = Sprite("Salvage skiff", "Art/Piece1.png", new(0, PaddleY), new(146, 28), 14, Secondary).Entity;
		_skiff = Box(_paddle, new(144, 23), BodyType.Kinematic);
		_sphere = Sprite("Cutting sphere", "Art/Piece0.png", new(0, PaddleY + 27), new(25), 15, Paper).Entity;
		_ball = Ball(_sphere, 11);
		var impact = _sphere.AddBehaviour<Impact>();
		impact.Began = Hit;
		impact.Ended = _ => _ends++;
		_cue = Label("Cradle cue", "", 0, -78, 17, Paper);
		_cells = Capacity;
		BuildBank();
	}

	private void BuildBank()
	{
		string[] layout = Banks[_bank];
		for (int row = 0; row < layout.Length; row++)
		{
			for (int col = 0; col < layout[row].Length; col++)
			{
				if (layout[row][col] != 'X') continue;
				int armor = _bank > 0 && row == 0 && col % 2 == 1 ? 2 : 1;
				Vector3 tint = Minerals[_bank] * (armor == 2 ? 0.48f : 1 - row * 0.08f);
				var art = Sprite("Mineral facet", "Art/Piece2.png", new((col - 4.5f) * 95, 216 - row * 40), new(91, 36), 6, tint);
				Box(art.Entity, new(90, 34), BodyType.Static, 1);
				_minerals.Add(art.Entity, new Mineral(art, armor));
			}
		}
		Cradle(BankNames[_bank]);
		Hud();
	}

	private void Hud()
	{
		Status(0, $"BANK {_bank + 1} / {Banks.Length}");
		Status(1, $"SALVAGE  {_points:00000}");
		Status(2, $"CELLS  {_cells}   FACETS  {_minerals.Count}");
	}

	private void Cradle(string label)
	{
		_flying = false;
		_nextVelocity = Vector2.Zero;
		_serveLock = 0.25f;
		_pace = Mode == 0 ? 585 + _bank * 65 : 695 + _bank * 65;
		_ball.LinearVelocity = Vector2.Zero;
		_ball.SetPosition(_paddle.Transform.Position + new Vector2(0, 30));
		_cue.Text = label + "\nENTER / SPACE TO LAUNCH";
	}

	protected override void Tick(float dt)
	{
		if (_advance)
		{
			_advance = false;
			if (_bank == Banks.Length - 1) { Finish("CORE RECOVERED"); return; }
			_bank++;
			_cells = Math.Min(Capacity, _cells + 1);
			BuildBank();
		}
		float move = Math.Clamp(Axis(0, 1) + Axis(4, 5), -1, 1);
		float x = _paddle.Transform.Position.X;
		float next = Math.Clamp(x + move * 710 * dt, -PaddleLimit, PaddleLimit);
		_paddleVelocity = (next - x) / Math.Max(0.0001f, dt);
		_skiff.LinearVelocity = new(_paddleVelocity, 0);
		if (!_flying)
		{
			_ball.SetPosition(new(next, PaddleY + 30));
			_serveLock -= dt;
			if (_serveLock <= 0 && Serve)
			{
				float direction = MathF.Abs(move) > 0.1f ? move : MathF.Abs(x) > 70 ? -MathF.Sign(x) : 1;
				_ball.LinearVelocity = Vector2.Normalize(new Vector2(direction * 0.38f, 1)) * _pace;
				_flying = true;
				_cue.Text = "";
				Sound("Start", 0.6f);
			}
			return;
		}
		if (_nextVelocity != Vector2.Zero)
		{
			_ball.LinearVelocity = _nextVelocity;
			_nextVelocity = Vector2.Zero;
		}
		Vector2 v = _ball.LinearVelocity;
		if (v.LengthSquared() > 1)
		{
			float vy = MathF.CopySign(Math.Max(210, MathF.Abs(v.Y)), v.Y);
			_ball.LinearVelocity = Vector2.Normalize(new Vector2(v.X, vy)) * _pace;
		}
		if (_sphere.Transform.Position.Y > -300) return;
		_cells--;
		Hud();
		Sound("Miss");
		if (_cells == 0) Finish("SALVAGE LOST");
		else Cradle("CELL SPENT");
	}

	private void Hit(Entity other)
	{
		if (!_flying || !Playing) return;
		_begins++;
		if (other == _paddle)
		{
			float offset = (_sphere.Transform.Position.X - _paddle.Transform.Position.X) / 73;
			float angle = Math.Clamp(offset * 1.04f + _paddleVelocity / 4000, -1.13f, 1.13f);
			_nextVelocity = new Vector2(MathF.Sin(angle), MathF.Cos(angle)) * _pace;
			_returns++;
			Sound("Hit");
		}
		else if (_minerals.TryGetValue(other, out Mineral? mineral))
		{
			_pace = Math.Min(1250, _pace + 14);
			if (--mineral.Hits == 0)
			{
				_minerals.Remove(other);
				other.Destroy();
				_crushed++;
				_points += 100 * (_bank + 1);
				_advance = _minerals.Count == 0;
				Sound(_advance ? "Clear" : "Break", 0.7f);
			}
			else { mineral.Art.SetColor(Minerals[_bank]); _points += 30; Sound("Hit", 0.65f); }
			Hud();
		}
		else Sound("Tap", 0.42f);
	}

	protected override object Snapshot()
	{
		Vector2 p = _sphere.Transform.Position, v = _ball.LinearVelocity;
		return new { Bank = _bank + 1, Cells = _cells, Points = _points, Minerals = _minerals.Count, Crushed = _crushed,
			Begins = _begins, Ends = _ends, Returns = _returns, Speed = _pace, Flying = _flying,
			X = p.X, Y = p.Y, Vx = v.X, Vy = v.Y, Paddle = _paddle.Transform.Position.X,
			Targets = _minerals.Keys.Select(entity => { Vector2 target = entity.Transform.Position; return new[] { target.X, target.Y }; }).ToArray() };
	}
}
