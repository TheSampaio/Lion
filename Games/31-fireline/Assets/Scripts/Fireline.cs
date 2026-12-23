using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class Fireline : TierFourGame
{
	private static readonly int[][] ControlsByRider = [[65,68,87,83,90,32], [263,262,265,264,344,257]];
	private sealed class Rider(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Foot, Aim = Vector2.UnitX;
		public float Fall, Ready, Grace;
		public int Lives = 5;
		public bool Grounded, Spread;
	}
	private sealed class Sentinel(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Home, Position;
		public int Health;
		public float Timer;
	}
	private readonly List<Entity> _set = [];
	private readonly Sentinel[] _foes = new Sentinel[21];
	private Rider[] _party = [];
	private Ledge[] _ledges = [];
	private Packet[] _rounds = [];
	private Entity _camera, _crate, _gate;
	private Vector2 _ammoPoint, _exit;
	private float _time;
	private int _stage, _fired, _hits, _fans, _jumps, _eight, _taken;
	private bool _vertical, _pickup;

	protected override string Title => "Fireline";
	protected override string Subtitle => "RAILBRIDGE EVACUATION";
	protected override string Brief => "BREAK THE WATCH POSTS / CROSS THE LIFT SHAFT";
	protected override string Controls => Mode == 0 ? "WASD MOVE / AIM   Z JUMP   SPACE FIRE" : "P1 WASD Z SPACE   P2 ARROWS RIGHT SHIFT ENTER";
	protected override string[] Modes => ["SOLO RELAY", "LOCAL TWO RIDERS"];
	protected override Vector3 Accent => new(1, 0.79f, 0.48f);
	protected override Vector3 Secondary => new(0.55f, 0.95f, 0.76f);

	protected override void Build()
	{
		_camera = AttachInterfaceToCamera();
		_party = new Rider[Mode == 0 ? 1 : 2];
		for (int i = 0; i < _party.Length; i++) _party[i] = new(Piece("Rail courier", 1, Vector2.Zero, new(48, 55), i == 0 ? Paper : Secondary, 21));
		for (int i = 0; i < _foes.Length; i++) _foes[i] = new(Piece(i == 20 ? "Watch core" : "Rail sentry", 3, Vector2.Zero, i == 20 ? new(117, 111) : new(40, 46), Accent, 15));
		_rounds = BuildPackets(102);
		_crate = Piece("Fan module", 0, Vector2.Zero, new(36), Accent, 14).Entity;
		_gate = Piece("Relay door", 2, Vector2.Zero, new(64, 101), Secondary, 11).Entity;
		AdvanceSector();
	}

	private void AdvanceSector()
	{
		_stage++; _time = 0; _vertical = _stage == 2;
		foreach (var entity in _set) entity.Destroy();
		_set.Clear();
		foreach (var packet in _rounds) Stop(packet);
		var stages = new List<Ledge>();
		if (_vertical)
		{
			stages.Add(new(-563, 564, -204));
			for (int i = 0; i < 14; i++)
			{
				float left = i % 2 == 0 ? -464 : -10;
				stages.Add(new(left, left + 480, -73 + i * 132));
			}
			_exit = new(205, 1695);
			_ammoPoint = new(-403, -176);
		}
		else
		{
			stages.AddRange([new(-560, 493, -204), new(589, 1460, -204), new(1568, 2445, -204)]);
			for (int i = 0; i < 9; i++)
			{
				float x = -90 + i * 238;
				stages.Add(new(x, x + 139, -92 + i % 2 * 63));
			}
			_exit = new(2310, -148);
			_ammoPoint = new(-222, -177);
		}
		_ledges = stages.ToArray();
		foreach (var ledge in _ledges)
		{
			float center = (ledge.Left + ledge.Right) / 2;
			_set.Add(Piece("Cantilever deck", 2, new(center, ledge.Top - 19), new(ledge.Right - ledge.Left, 38), Secondary * 0.57f, 6).Entity);
			for (float x = ledge.Left + 36; x < ledge.Right - 16; x += 88)
			{
				_set.Add(Rect("Deck edge signal", x, ledge.Top - 11, 31, 4, Accent * 0.52f, 8).Entity);
				_set.Add(Rect("Cantilever support", x, ledge.Top - 69, 9, 108, Secondary * 0.24f, 2).Entity);
			}
		}
		for (int i = 0; i < _party.Length; i++)
		{
			if (_party[i].Lives <= 0) _party[i].Lives = 1;
			Spawn(_party[i], -382 + i * 38);
		}
		for (int i = 0; i < _foes.Length; i++)
		{
			var foe = _foes[i];
			var deck = _ledges[Math.Min(_ledges.Length - 1, 1 + i % (_ledges.Length - 1))];
			foe.Home = _vertical ? new((deck.Left + deck.Right) / 2 + (i % 3 - 1) * 72, deck.Top + 28)
				: new(i == 0 ? 105 : 300 + i * 105, i % 4 == 0 ? -170 : -175 + (i % 3) * 63);
			if (i == _foes.Length - 1) foe.Home = _exit - new Vector2(99, 0);
			foe.Health = i == _foes.Length - 1 ? 13 + _stage * 8 : i < 14 + _stage * 2 ? 2 : 0;
			foe.Timer = 0.6f + i % 5 * 0.19f;
			Paint(foe.Art, foe.Home, i % 3 == 0 ? Accent : new(1, 0.54f, 0.46f), foe.Health > 0);
			foe.Position = foe.Home;
		}
		_pickup = true;
		_crate.Transform.Position = _ammoPoint; _crate.SetVisible(true);
		_gate.Transform.Position = _exit; _gate.SetVisible(false);
	}

	private static void Spawn(Rider rider, float x)
	{
		rider.Foot = new(x, -204); rider.Fall = 0; rider.Grace = 1.8f; rider.Grounded = true;
		rider.Art.Entity.SetVisible(true);
	}

	protected override void Simulate()
	{
		_time += Step;
		Vector2 front = new(-382, -204);
		int crew = 0;
		for (int i = 0; i < _party.Length; i++)
		{
			var rider = _party[i];
			if (rider.Lives <= 0) continue;
			MoveRider(rider, i);
			front = Vector2.Max(front, rider.Foot);
			crew++;
		}
		if (crew == 0) { Finish("EVACUATION LOST"); return; }
		var target = _vertical ? new Vector2(0, Math.Clamp(front.Y + 122, 0, 1510)) : new Vector2(Math.Clamp(front.X + 211, 0, 1850), 0);
		_camera.Transform.Position = Vector2.Lerp(_camera.Transform.Position, target, 6 * Step);
		var camera = _camera.Transform.Position;
		foreach (var foe in _foes)
		{
			if (foe.Health <= 0 || !Near(foe.Home, camera, 790)) continue;
			foe.Position = foe.Home + new Vector2(MathF.Sin(_time * 2.1f + foe.Home.X * 0.01f) * 39, MathF.Cos(_time * 1.7f) * (foe == _foes[^1] ? 55 : 8));
			foe.Art.Entity.Transform.Position = foe.Position;
			if ((foe.Timer -= Step) > 0) continue;
			Rider? mark = _party.FirstOrDefault(hero => hero.Lives > 0 && Near(hero.Foot, foe.Position, 485));
			if (mark is null) continue;
			foe.Timer = foe == _foes[^1] ? 0.51f : 1.55f;
			var velocity = Unit(mark.Foot + new Vector2(0, 25) - foe.Position) * 295;
			Launch(_rounds, foe.Position, velocity, 2.2f, 1, 1, Accent);
			if (foe == _foes[^1]) Launch(_rounds, foe.Position, velocity + new Vector2(0, 148), 2.2f, 1, 1, Accent);
		}
		foreach (var packet in _rounds)
		{
			if (packet.Life <= 0) continue;
			Move(packet);
			if (packet.Side == 0)
			{
				foreach (var foe in _foes)
				{
					if (foe.Health <= 0 || !SweptNear(packet.Previous, packet.Position, foe.Position, foe == _foes[^1] ? 54 : 26)) continue;
					foe.Health--; _hits++; Stop(packet); if (foe.Health == 0) { foe.Art.Entity.SetVisible(false); Sound("Break", 0.34f); }
					break;
				}
			}
			else
			{
				foreach (var rider in _party)
				{
					if (rider.Lives <= 0 || rider.Grace > 0 || !SweptNear(packet.Previous, packet.Position, rider.Foot + new Vector2(0, 23), 24)) continue;
					Stop(packet); Hurt(rider); break;
				}
			}
		}
		bool open = _foes[^1].Health <= 0;
		_gate.SetVisible(open);
		if (open && _party.Any(rider => rider.Lives > 0 && Near(rider.Foot, _exit, 88)))
		{
			if (_stage == 3) Finish("ALL LIFTS CLEAR"); else { Sound("Clear"); AdvanceSector(); }
		}
		Status(0, $"SECTOR {_stage} / 3   CREW {crew}");
		Status(1, $"HITS {_hits:000}   LIVES {_party.Sum(rider => rider.Lives)}");
		Status(2, open ? "RELAY OPEN" : _vertical ? "ASCENT SHAFT" : _party.Any(rider => rider.Spread) ? "FAN MODULE" : "RAILBRIDGE");
	}

	private void MoveRider(Rider rider, int index)
	{
		int[] keys = ControlsByRider[index];
		float x = (Key(keys[1]) ? 1 : 0) - (Key(keys[0]) ? 1 : 0);
		float y = (Key(keys[2]) ? 1 : 0) - (Key(keys[3]) ? 1 : 0);
		if (x != 0 || y != 0) rider.Aim = Unit(new(x, y));
		if (Edge(keys[4]) && rider.Grounded) { rider.Fall = 624; _jumps++; Sound("Tap", 0.23f); }
		var old = rider.Foot;
		rider.Fall -= 1070 * Step;
		rider.Foot += new Vector2(x * 255 * Step, rider.Fall * Step);
		rider.Foot.X = Math.Clamp(rider.Foot.X, -535, _vertical ? 535 : 2380);
		rider.Grounded = false;
		foreach (var ledge in _ledges)
		{
			if (!ledge.Land(old, rider.Foot, out var point)) continue;
			rider.Foot.Y = point.Y; rider.Grounded = true; rider.Fall = 0;
		}
		rider.Grace -= Step;
		if (rider.Foot.Y < -349) { rider.Grace = 0; Hurt(rider); }
		Vector2 pointOnBody = rider.Foot + new Vector2(0, 26);
		rider.Art.Entity.Transform.Position = pointOnBody;
		rider.Art.FlipX = rider.Aim.X < 0;
		if (_pickup && Near(pointOnBody, _ammoPoint, 42))
		{
			_pickup = false; rider.Spread = true; _taken++; _crate.SetVisible(false); Sound("Start");
		}
		if ((rider.Ready -= Step) > 0 || !Key(keys[5])) return;
		rider.Ready = 0.137f; _fired++;
		Launch(_rounds, pointOnBody + rider.Aim * 23, rider.Aim * 740, 1.26f, 0, 1, Secondary);
		if (rider.Aim.X != 0 && rider.Aim.Y != 0) _eight++;
		if (!rider.Spread) { Sound("Tap", 0.19f); return; }
		Vector2 cross = new(-rider.Aim.Y, rider.Aim.X);
		Launch(_rounds, pointOnBody, rider.Aim * 700 + cross * 160, 1.13f, 0, 1, Secondary);
		Launch(_rounds, pointOnBody, rider.Aim * 700 - cross * 160, 1.13f, 0, 1, Secondary);
		_fans++; Sound("Tap", 0.24f);
	}

	private void Hurt(Rider rider)
	{
		if (rider.Grace > 0) return;
		rider.Lives--; rider.Spread = false; Sound("Miss");
		if (rider.Lives > 0) Spawn(rider, -382);
		else rider.Art.Entity.SetVisible(false);
	}

	protected override object Snapshot() => new { Stage = _stage, Crew = _party.Length, Shots = _fired, Diagonals = _eight, Hits = _hits, Spread = _fans, Pickups = _taken, Jumps = _jumps };
}
