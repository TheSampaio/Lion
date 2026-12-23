using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class ArcadeBrawl : TierFourGame
{
	private readonly record struct MoveInfo(int Startup, int Active, int Total, float Reach, float Height, int Damage, int Stun, bool Low = false);
	private static readonly MoveInfo[] Moves =
	[
		new(4,4,16,72,46,8,14), new(7,5,22,91,24,12,18,true),
		new(9,5,32,115,65,17,23), new(7,11,36,168,69,21,28)
	];
	private static readonly int[][] Keys = [[65,68,87,83,70,71,72], [263,262,265,264,74,75,76]];
	private sealed class Brawler(SpriteRenderer sprite, SpriteRenderer bar, int slot)
	{
		public readonly SpriteRenderer Sprite = sprite, Bar = bar;
		public readonly int Slot = slot;
		public readonly int[] Directions = new int[39];
		public float X, Y, Air;
		public int Life, Facing, Stun, Move = -1, Frame, Buffer = -1, BufferLife, Combo, ComboLife, Wins;
		public bool Duck, Block, Connected;
	}
	private readonly Brawler[] _roster = new Brawler[2];
	private readonly Entity[] _sparks = new Entity[12];
	private readonly Vector2[] _sparkPoints = new Vector2[12];
	private readonly float[] _sparkLife = new float[12];
	private TextRenderer _banner = null!;
	private int _round, _tick, _hits, _motions, _combos, _blocked, _decisions, _moves;
	private float _clock, _break, _aiBeat;
	private bool _started;
	private readonly Random _random = new(38439);

	protected override string Title => "Arcade Brawl";
	protected override string Subtitle => "NIGHT MARKET RING";
	protected override string Brief => "WIN TWO ROUNDS / BUFFER A QUARTER CIRCLE FOR A BURST";
	protected override string Controls => Mode == 1 ? "P1 WASD F G H   P2 ARROWS J K L" : "WASD GUARD / MOVE   F JAB   G SWEEP   H HEAVY";
	protected override string[] Modes => ["MATCH VS CPU", "LOCAL DUEL", "EXPERT CPU"];
	protected override Vector3 Accent => new(0.98f, 0.78f, 0.50f);
	protected override Vector3 Secondary => new(0.56f, 0.88f, 1);

	protected override void Build()
	{
		Rect("Night market ring", 0, -195, 1119, 65, new(0.31f, 0.23f, 0.39f), 6);
		Rect("Ring edge", 0, -162, 1119, 5, Accent * 0.80f, 8);
		for (int i = 0; i < 12; i++)
		{
			float x = (i - 5.5f) * 104;
			Rect("Market stand", x, 24, 11, 351, Secondary * 0.18f, 1);
			Piece("Market lantern", 0, new(x, 129 + i % 2 * 28), new(36, 48), Accent * (0.27f + i % 3 * 0.11f), 2);
		}
		Rect("Sun vitality rail", -322, 241, 417, 19, Accent * 0.26f, 11);
		Rect("Moon vitality rail", 322, 241, 417, 19, Secondary * 0.26f, 11);
		for (int i = 0; i < _roster.Length; i++)
		{
			var sprite = Piece(i == 0 ? "Sun Market contender" : "Moon Market contender", i == 0 ? 1 : 3, Vector2.Zero, new(103, 126), i == 0 ? Accent : Secondary, 19);
			var bar = Rect("Vitality", i == 0 ? -322 : 322, 241, 415, 13, i == 0 ? Accent : Secondary, 12);
			_roster[i] = new(sprite, bar, i);
		}
		for (int i = 0; i < _sparks.Length; i++)
		{
			_sparks[i] = Piece("Contact flash", 0, Vector2.Zero, new(31), Paper, 25).Entity;
			_sparks[i].SetVisible(false);
		}
		_banner = Label("Match call", "", 0, 122, 28, Paper);
		NextRound();
	}
	private void NextRound()
	{
		_round++; _clock = 59; _started = false; _break = 0.75f; _aiBeat = 0.31f;
		for (int i = 0; i < _roster.Length; i++)
		{
			var fighter = _roster[i]; fighter.X = i == 0 ? -123 : 123; fighter.Y = 0; fighter.Air = 0;
			fighter.Facing = i == 0 ? 1 : -1; fighter.Life = 100; fighter.Move = -1; fighter.Buffer = -1;
			fighter.Stun = 0; fighter.Combo = 0; fighter.Duck = false; fighter.Block = false;
			Array.Clear(fighter.Directions);
			Draw(fighter);
		}
		_banner.Text = $"ROUND {_round}";
	}
	protected override void Simulate()
	{
		_tick++;
		if (_break > 0)
		{
			_break -= Step;
			if (_break <= 0)
			{
				if (!_started) { _started = true; _banner.Text = ""; }
				else if (_roster.Any(fighter => fighter.Wins >= 2)) Finish(_roster[0].Wins >= 2 ? "SUN MARKET CHAMPION" : "MOON MARKET CHAMPION");
				else NextRound();
			}
			UpdateHud();
			return;
		}
		_clock -= Step;
		UpdateFighter(_roster[0], _roster[1], true);
		UpdateFighter(_roster[1], _roster[0], Mode == 1);
		var first = _roster[0]; var second = _roster[1];
		// Evaluate contacts before applying hit stun so simultaneous strikes trade.
		bool left = CanConnect(first, second), right = CanConnect(second, first);
		if (left) Connect(first, second);
		if (right) Connect(second, first);
		float spacing = MathF.Abs(first.X - second.X);
		if (spacing < 66 && first.Y < 35 && second.Y < 35)
		{
			float direction = first.X <= second.X ? -1 : 1;
			float correction = (66 - spacing) * 0.5f;
			first.X = Math.Clamp(first.X + direction * correction, -532, 532);
			second.X = Math.Clamp(second.X - direction * correction, -532, 532);
		}
		foreach (var fighter in _roster) Draw(fighter);
		for (int i = 0; i < _sparks.Length; i++)
		{
			if (_sparkLife[i] <= 0) continue;
			_sparkLife[i] -= Step; _sparkPoints[i].Y += 90 * Step;
			_sparks[i].Transform.Position = _sparkPoints[i]; _sparks[i].SetVisible(_sparkLife[i] > 0);
		}
		if (first.Life <= 0 || second.Life <= 0 || _clock <= 0)
		{
			if (first.Life > second.Life) first.Wins++;
			if (second.Life > first.Life) second.Wins++;
			_banner.Text = first.Life == second.Life ? "DRAW" : first.Life > second.Life ? "SUN TAKES ROUND" : "MOON TAKES ROUND";
			_break = 1.45f;
		}
		UpdateHud();
	}
	private void UpdateFighter(Brawler fighter, Brawler other, bool human)
	{
		if (fighter.Move < 0) fighter.Facing = fighter.X <= other.X ? 1 : -1;
		int axis = 0, move = -1;
		bool down = false, jump = false;
		if (human)
		{
			int[] keys = Keys[fighter.Slot];
			axis = (Key(keys[1]) ? 1 : 0) - (Key(keys[0]) ? 1 : 0);
			down = Key(keys[3]); jump = Edge(keys[2]);
			int relative = axis * fighter.Facing;
			fighter.Directions[_tick % fighter.Directions.Length] = down ? relative > 0 ? 3 : 2 : relative > 0 ? 6 : 5;
			for (int i = 0; i < 3; i++) if (Edge(keys[4 + i])) move = i;
			if (move >= 0 && Motion(fighter)) { move = 3; _motions++; }
		}
		else
		{
			float spacing = Math.Abs(other.X - fighter.X);
			axis = spacing > 74 ? fighter.Facing : 0;
			_aiBeat -= Step;
			if (_aiBeat <= 0)
			{
				_aiBeat = (Mode == 2 ? 0.13f : 0.38f) + _random.NextSingle() * 0.44f;
				if (spacing < 115) { move = _random.Next(Mode == 2 ? 4 : 3); _decisions++; }
			}
			if (other.Move >= 0 && other.Frame < 7 && spacing < 105 && _tick % 55 < 20) axis = -fighter.Facing;
			down = _tick % 151 is > 127 and < 143;
		}
		fighter.Duck = down && fighter.Y <= 0;
		fighter.Block = axis * fighter.Facing < 0 && fighter.Y <= 0 && fighter.Move < 0;
		if (move >= 0) { fighter.Buffer = move; fighter.BufferLife = 12; }
		fighter.ComboLife--;
		if (fighter.ComboLife <= 0) fighter.Combo = 0;
		if (fighter.Stun > 0) { fighter.Stun--; fighter.Move = -1; }
		else
		{
			bool canCancel = fighter.Move >= 0 && fighter.Connected && fighter.Frame >= 8 && fighter.Buffer >= 2;
			if (fighter.BufferLife > 0 && (fighter.Move < 0 || canCancel))
			{
				fighter.Move = fighter.Buffer; fighter.Frame = 0; fighter.Connected = false; fighter.BufferLife = 0;
				_moves++; Sound(fighter.Move >= 2 ? "Hit" : "Tap", 0.22f);
			}
			if (fighter.Move >= 0)
			{
				fighter.Frame++;
				if (fighter.Frame >= Moves[fighter.Move].Total) fighter.Move = -1;
				else if (fighter.Move == 3 && fighter.Frame < 16) fighter.X += fighter.Facing * 5;
			}
			else
			{
				fighter.X += axis * (fighter.Duck ? 58 : 213) * Step;
				if (jump && fighter.Y <= 0) fighter.Air = 448;
			}
		}
		fighter.BufferLife--;
		fighter.Air -= 1040 * Step;
		fighter.Y += fighter.Air * Step;
		if (fighter.Y < 0) { fighter.Y = 0; fighter.Air = 0; }
		fighter.X = Math.Clamp(fighter.X, -532, 532);
	}
	private bool Motion(Brawler fighter)
	{
		ReadOnlySpan<int> order = [6, 3, 2];
		int matched = 0;
		for (int after = 0; after < 32 && _tick >= after; after++)
		{
			if (fighter.Directions[(_tick - after) % fighter.Directions.Length] != order[matched]) continue;
			if (++matched == order.Length) { Array.Clear(fighter.Directions); return true; }
		}
		return false;
	}
	private static bool CanConnect(Brawler fighter, Brawler other)
	{
		if (fighter.Move < 0 || fighter.Connected) return false;
		var move = Moves[fighter.Move];
		float dx = (other.X - fighter.X) * fighter.Facing;
		float hitY = fighter.Y + move.Height;
		return fighter.Frame >= move.Startup && fighter.Frame < move.Startup + move.Active
			&& dx > -11 && dx < move.Reach && hitY >= other.Y && hitY <= other.Y + (other.Duck ? 56 : 91);
	}
	private void Connect(Brawler hitter, Brawler other)
	{
		var move = Moves[hitter.Move];
		hitter.Connected = true;
		bool guard = other.Block && (!move.Low || other.Duck);
		other.Life = Math.Max(0, other.Life - (guard ? Math.Max(1, move.Damage / 5) : move.Damage));
		other.Stun = guard ? 8 : move.Stun;
		other.X = Math.Clamp(other.X + hitter.Facing * (guard ? 13 : 22), -534, 534);
		if (guard) _blocked++;
		else { _hits++; hitter.Combo++; hitter.ComboLife = 49; if (hitter.Combo >= 2) _combos++; }
		for (int i = 0; i < _sparks.Length; i++)
		{
			if (_sparkLife[i] > 0) continue;
			_sparkLife[i] = 0.20f; _sparkPoints[i] = new(other.X, -131 + other.Y + move.Height);
			_sparks[i].Transform.Position = _sparkPoints[i]; _sparks[i].SetVisible(true); break;
		}
		Sound(guard ? "Tap" : "Break", 0.38f);
	}
	private void Draw(Brawler fighter)
	{
		fighter.Sprite.FlipX = fighter.Facing < 0;
		fighter.Sprite.Entity.Transform.State = new()
		{
			Position = new(fighter.X, -101 + fighter.Y - (fighter.Duck ? 25 : 0)),
			Scale = new(fighter.Move >= 0 ? 1.07f : 1, fighter.Duck ? 0.70f : 1),
			Rotation = fighter.Move >= 0 ? -fighter.Facing * 8 : 0
		};
		fighter.Sprite.SetColor(fighter.Stun > 0 && fighter.Stun % 4 < 2 ? Paper : fighter.Slot == 0 ? Accent : Secondary);
		float width = Math.Max(1, fighter.Life * 4.15f);
		fighter.Bar.SetRegion(Vector2.Zero, Vector2.One, new(width, 13));
		fighter.Bar.Entity.Transform.Position = new(fighter.Slot == 0 ? -530 + width / 2 : 530 - width / 2, 241);
	}
	private void UpdateHud()
	{
		Status(0, $"SUN MARKET  {_roster[0].Wins}");
		Status(1, $"ROUND {_round}   {Math.Max(0,(int)Math.Ceiling(_clock)):00}");
		Status(2, $"{_roster[1].Wins}  MOON MARKET");
		if (_break <= 0) _banner.Text = _roster[0].Combo >= 2 ? $"{_roster[0].Combo} HIT CHAIN" : "";
	}
	protected override object Snapshot() => new { Round = _round, Hits = _hits, Motions = _motions, Combos = _combos, Blocks = _blocked, CPU = _decisions, Moves = _moves, Sun = _roster[0].Life, Moon = _roster[1].Life };
}
