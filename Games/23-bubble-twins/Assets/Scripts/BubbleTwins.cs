using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class BubbleTwins : TierThreeGame
{
	private static Relay? _pending;
	private sealed record Relay(int Mode, int Room, int Lives, int Score, int Captures, int Pops);
	private sealed class Twin(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Foot, Velocity;
		public bool Grounded;
		public float Facing = 1, Ready;
	}
	private sealed class Driftling(SpriteRenderer art, Vector2 position)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Position = position;
		public float Direction = -1;
		public int State;
	}
	private sealed class Bubble(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Position, Velocity;
		public float Age;
		public int Captive = -1;
	}
	private readonly Bubble[] _bubbles = new Bubble[12];
	private Driftling[] _foes = [];
	private Twin[] _twins = [];
	private Ledge[] _ledges = [];
	private int _room = 1, _lives, _score, _captures, _pops, _jumps, _cleared;
	private float _grace, _nextRoom;

	protected override string Title => "Bubble Twins";
	protected override string Subtitle => "TIDEGLASS OBSERVATORY";
	protected override string Brief => "TRAP DRIFTLINGS / TOUCH THEIR BUBBLES / CLEAR 100 ROOMS";
	protected override string Controls => Mode == 0 ? "A / D MOVE   W JUMP   SPACE BUBBLE" : "P1 A D W SPACE   P2 LEFT RIGHT UP ENTER";
	protected override string[] Modes => ["SOLO TIDE", "LOCAL TWINS"];
	protected override Vector3 Accent => new(1, 0.66f, 0.92f);
	protected override Vector3 Secondary => new(0.46f, 0.91f, 1);
	protected override int? ContinueMode
	{
		get
		{
			if (_pending is not Relay relay) return null;
			_pending = null;
			_room = relay.Room; _lives = relay.Lives; _score = relay.Score; _captures = relay.Captures; _pops = relay.Pops;
			return relay.Mode;
		}
	}

	protected override void Build()
	{
		if (_room == 1) _lives = Mode == 0 ? 6 : 9;
		var platforms = new List<Ledge>
		{
			new(-550, 550, -225), new(-496, -150, -111), new(145, 496, -111),
			new(-298, 308, 20), new(-412 + _room % 5 * 26, 391 - _room % 7 * 21, 145)
		};
		var random = new Random(_room * 439);
		if (_room > 1)
		{
			for (int i = 1; i < platforms.Count - 1; i++)
			{
				var band = platforms[i];
				platforms[i] = new(band.Left + random.Next(-26, 75), band.Right + random.Next(-65, 32), band.Top + random.Next(-22, 30));
			}
			if (_room % 3 == 0) platforms.Add(new(-110, 106, -145));
		}
		_ledges = platforms.ToArray();
		foreach (var ledge in _ledges)
		{
			float x = (ledge.Left + ledge.Right) * 0.5f, width = ledge.Right - ledge.Left;
			Rect("Tideglass platform", x, ledge.Top - 10, width, 20, Secondary * 0.29f, 4);
			Rect("Tideglass refraction", x, ledge.Top - 2, width, 4, Secondary * 0.74f, 5);
			for (float rib = ledge.Left + 24; rib < ledge.Right - 12; rib += 42)
				Rect("Platform transom", rib, ledge.Top - 12, 12, 5, Secondary * 0.47f, 5);
		}
		_twins = new Twin[Mode == 0 ? 1 : 2];
		for (int i = 0; i < _twins.Length; i++)
		{
			var foot = new Vector2(i == 0 ? -410 : 392, -225);
			_twins[i] = new(Piece("Tide keeper", 1, foot + new Vector2(0, 21), new(48), i == 0 ? Accent : Secondary, 19)) { Foot = foot, Grounded = true, Facing = i == 0 ? 1 : -1 };
		}
		int count = Math.Min(8, 2 + (_room - 1) / 13);
		_foes = new Driftling[count];
		for (int i = 0; i < count; i++)
		{
			var ledge = _ledges[i == 0 ? 0 : i % _ledges.Length];
			Vector2 place = new(i == 0 ? -207 : (ledge.Left + ledge.Right) / 2, ledge.Top + 19);
			_foes[i] = new(Piece("Glass driftling", 3, place, new(41), i % 2 == 0 ? Secondary : new(1, 0.83f, 0.44f), 13), place);
		}
		for (int i = 0; i < _bubbles.Length; i++)
		{
			var art = Sprite("Rising bubble", "Art/Bubble.png", Vector2.Zero, new(58), 15, Secondary);
			art.Entity.SetVisible(false);
			_bubbles[i] = new(art);
		}
		_grace = 1;
		ShowHud();
	}

	protected override void Simulate()
	{
		_grace -= Step;
		for (int i = 0; i < _twins.Length; i++) MoveTwin(_twins[i], i);
		foreach (var enemy in _foes)
		{
			if (enemy.State != 0) continue;
			enemy.Position.X += enemy.Direction * (57 + _room / 2) * Step;
			var floor = _ledges.First(ledge => MathF.Abs(ledge.Top + 19 - enemy.Position.Y) < 1);
			if (enemy.Position.X <= floor.Left + 18 || enemy.Position.X >= floor.Right - 18) enemy.Direction *= -1;
			Paint(enemy.Art, enemy.Position, enemy.Art.Order % 2 == 0 ? Secondary : new(1, 0.76f, 0.53f));
			foreach (var twin in _twins)
			{
				if (_grace > 0 || !Near(twin.Foot + new Vector2(0, 19), enemy.Position, 32)) continue;
				_lives--; _grace = 1.6f; twin.Foot = new(-411, -225); Sound("Miss");
				if (_lives <= 0) { Finish("TIDE LOST"); return; }
			}
		}
		foreach (var bubble in _bubbles) UpdateBubble(bubble);
		if (_foes.All(foe => foe.State == 2))
		{
			if (_nextRoom == 0) { _cleared++; Sound("Clear"); }
			_nextRoom += Step;
			if (_nextRoom >= 0.85f)
			{
				if (_room == 100) Finish("OBSERVATORY RESTORED");
				else
				{
					_pending = new(Mode, _room + 1, _lives, _score, _captures, _pops);
					World.Load($"Scenes/Room{_room + 1:000}.lnscene");
				}
			}
		}
		ShowHud();
	}
	private void MoveTwin(Twin twin, int index)
	{
		if ((twin.Ready -= Step) <= 0 && Key(index == 0 ? 32 : 257)) Launch(twin);
		int direction = (Key(index == 0 ? 68 : 262) ? 1 : 0) - (Key(index == 0 ? 65 : 263) ? 1 : 0);
		if (direction != 0) { twin.Facing = direction; twin.Art.FlipX = direction < 0; }
		if (Edge(index == 0 ? 87 : 265) && twin.Grounded)
		{
			twin.Velocity.Y = 560; twin.Grounded = false; _jumps++; Sound("Tap", 0.30f);
		}
		Vector2 old = twin.Foot;
		twin.Velocity.Y -= 1000 * Step;
		twin.Foot.X = Wrap(twin.Foot.X + direction * 290 * Step, 544);
		twin.Foot.Y += twin.Velocity.Y * Step;
		twin.Grounded = false;
		foreach (var ledge in _ledges) LandOn(twin, old, ledge);
		foreach (var bubble in _bubbles)
			if (bubble.Age > 0.28f && bubble.Captive < 0)
				LandOn(twin, old, new(bubble.Position.X - 24, bubble.Position.X + 24, bubble.Position.Y + 23));
		twin.Art.Entity.Transform.Position = twin.Foot + new Vector2(0, 21);
	}
	private static void LandOn(Twin twin, Vector2 old, Ledge surface)
	{
		if (!surface.Land(old, twin.Foot, out var landing)) return;
		twin.Foot.Y = landing.Y; twin.Grounded = true; twin.Velocity.Y = 0;
	}
	private void Launch(Twin twin)
	{
		foreach (var bubble in _bubbles)
		{
			if (bubble.Age != 0) continue;
			bubble.Age = Step; bubble.Captive = -1;
			bubble.Position = twin.Foot + new Vector2(twin.Facing * 33, 20);
			bubble.Velocity = new(twin.Facing * 410, 0);
			bubble.Art.SetColor(Secondary);
			bubble.Art.Entity.SetVisible(true);
			twin.Ready = 0.34f; Sound("Tap", 0.33f); return;
		}
	}
	private void UpdateBubble(Bubble bubble)
	{
		if (bubble.Age <= 0) return;
		bubble.Age += Step;
		if (bubble.Age > 0.5f || bubble.Captive >= 0)
		{
			bubble.Velocity.X = MoveTowards(bubble.Velocity.X, 0, 1100 * Step);
			bubble.Velocity.Y = MoveTowards(bubble.Velocity.Y, 86, 290 * Step);
		}
		bubble.Position += bubble.Velocity * Step;
		bubble.Art.Entity.Transform.Position = bubble.Position;
		if (bubble.Captive >= 0)
		{
			var enemy = _foes[bubble.Captive];
			enemy.Art.Entity.Transform.Position = bubble.Position;
			if (_twins.Any(twin => Near(twin.Foot + new Vector2(0, 21), bubble.Position, 41)))
			{
				enemy.State = 2; enemy.Art.Entity.SetVisible(false);
				_score += 120; _pops++; Sound("Break");
				bubble.Age = 0; bubble.Art.Entity.SetVisible(false); return;
			}
			if (bubble.Age > 4.7f || bubble.Position.Y > 243)
			{
				enemy.State = 0; enemy.Art.Entity.Transform.Position = enemy.Position;
				bubble.Age = 0; bubble.Art.Entity.SetVisible(false);
			}
			return;
		}
		for (int i = 0; i < _foes.Length; i++)
		{
			var enemy = _foes[i];
			if (enemy.State != 0 || !Near(enemy.Position, bubble.Position, 32)) continue;
			bubble.Captive = i; bubble.Velocity = new(0, 48); enemy.State = 1; _captures++;
			bubble.Art.SetColor(Accent); Sound("Hit"); return;
		}
		if (bubble.Position.Y > 245 || MathF.Abs(bubble.Position.X) > 602 || bubble.Age > 4.7f)
		{
			bubble.Age = 0; bubble.Art.Entity.SetVisible(false);
		}
	}
	private void ShowHud()
	{
		Status(0, $"ROOM {_room:000} / 100");
		Status(1, $"PEARLS {_score:00000}   CREW {_lives}");
		Status(2, $"DRIFTLINGS {_foes.Count(foe => foe.State != 2):00}");
	}
	protected override object Snapshot() => new { Room = _room, Captures = _captures, Pops = _pops, Jumps = _jumps, Cleared = _cleared };
}
