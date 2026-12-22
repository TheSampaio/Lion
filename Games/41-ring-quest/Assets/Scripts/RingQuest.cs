using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class RingQuest : TierFiveGame
{
	private static readonly string[] Places = ["POLLEN TURN", "VERDANT SPILLWAY", "BELL MIRE", "SEED VAULT"];
	private static readonly string[] Commands = ["RENEW", "SPARK", "RALLY", "TONIC"];
	private static readonly string[] Names = ["TERN", "MORA", "FEN"];
	private static readonly Vector3[] Colors = [new(1,0.83f,0.44f),new(0.53f,0.94f,0.74f),new(0.75f,0.69f,1)];
	private sealed class Ally(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Place, Aim = Vector2.UnitX;
		public int Life = 7;
		public float Stamina = 100, Cooldown, Grace;
	}
	private sealed class Foe(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Place;
		public int Life;
		public float Attack;
	}
	private readonly Ally[] _party = new Ally[3];
	private readonly Foe[] _foes = new Foe[10];
	private readonly Entity[] _ringArt = new Entity[4];
	private readonly SpriteRenderer[] _ringNodes = new SpriteRenderer[4], _shrubs = new SpriteRenderer[25];
	private readonly TextRenderer[] _ringText = new TextRenderer[4];
	private SpriteRenderer _meter = null!;
	private TextRenderer _message = null!, _name = null!, _ringCenter = null!;
	private Entity _guide, _gate, _relic, _burst;
	private Packet[] _spells = [];
	private Vector2 _relicPoint;
	private int _map, _lead, _spores, _tonics = 3, _essence = 4, _ringChoice, _dialogs, _opens, _orders, _swings, _hits, _aid, _taken, _swaps;
	private float _hint, _slash, _time;
	private bool _menu, _offering;

	protected override string Title => "Ring Quest";
	protected override string Subtitle => "THE LANTERN ROOTS";
	protected override string Brief => "FOLLOW THE GARDENER / FIGHT WITH THREE WARDENS / RESEED THE VAULT";
	protected override string Controls => "WASD MOVE   SPACE STRIKE   Q SWAP   TAB RING   E TALK";
	protected override string[] Modes => ["GARDEN JOURNEY", "WILD ROOTS"];
	protected override Vector3 Accent => new(1,0.82f,0.43f);
	protected override Vector3 Secondary => new(0.52f,0.91f,0.65f);

	protected override void Build()
	{
		Rect("Moss bed", 0, -4, 1115, 490, new(0.12f,0.25f,0.21f), 0);
		for (int i = 0; i < 14; i++)
		{
			float x = -516 + i * 80;
			Rect("Root crossing", x, -2, 2, 471, Secondary * 0.13f, 1);
			Rect("Water trace", 0, -212 + i * 32, 1106, 2, Secondary * 0.14f, 1);
		}
		Rect("Garden path", 0, -5, 1112, 52, Accent * 0.30f, 2);
		for (int i = 0; i < _shrubs.Length; i++) _shrubs[i] = Piece("Root bed", 2, Vector2.Zero, new(58,46), Secondary, 4);
		for (int i = 0; i < _party.Length; i++) _party[i] = new(Piece("Root warden", 1, Vector2.Zero, new(48,52), Colors[i], 16 + i));
		for (int i = 0; i < _foes.Length; i++) _foes[i] = new(Piece("Pollen hound", 3, Vector2.Zero, new(48), new(1,0.53f,0.45f), 12));
		_spells = BuildPackets(34, 14);
		_guide = Piece("Lantern gardener", 1, new(-448,43), new(47,52), Secondary, 15).Entity;
		_gate = Piece("Root arch", 2, new(543,0), new(57,91), Accent, 7).Entity;
		_relic = Piece("Lumen seed", 0, Vector2.Zero, new(29), Accent, 11).Entity;
		_burst = Rect("Blade reach", 0, 0, 55, 7, Accent, 19).Entity;
		_name = Label("Garden plaque", "", 0, 263, 16, Accent);
		_message = Label("Dialogue", "", 0, -259, 16, Paper);
		Rect("Leader stamina", -421, 265, 170, 8, Secondary * 0.21f, 20);
		_meter = Rect("Remaining stamina", -421, 265, 170, 5, Secondary, 21);
		for (int i = 0; i < _ringArt.Length; i++)
		{
			Vector2 point = RingPoint(i);
			_ringArt[i] = Rect("Ring command", point.X, point.Y, 143, 52, new(0.08f,0.15f,0.14f), 100).Entity;
			_ringNodes[i] = Piece("Ring seed", 0, point + new Vector2(-50, 0), new(17), Accent, 103);
			_ringText[i] = Label("Ability text", Commands[i], point.X + 9, point.Y, 15, Paper);
		}
		_ringCenter = Label("Ring menu", "ROOT RING", 0, 0, 21, Accent);
		ShowRing(false);
		EnterGarden();
	}

	private static Vector2 RingPoint(int slot) => slot switch { 0 => new(0,119), 1 => new(186,0), 2 => new(0,-104), _ => new(-186,0) };
	private void EnterGarden()
	{
		_map++; _name.Text = Places[_map - 1];
		_time = 0;
		for (int i = 0; i < _party.Length; i++) _party[i].Place = new(-412 - 31 * i,-7 - i * 24);
		var random = new Random(41371 + _map * 17);
		for (int i = 0; i < _shrubs.Length; i++)
			Paint(_shrubs[i], new(random.Next(-482,480), (i % 2 == 0 ? 1 : -1) * random.Next(79,223)), Secondary * (0.24f + i % 5 * 0.11f));
		for (int i = 0; i < _foes.Length; i++)
		{
			var foe = _foes[i];
			foe.Life = i < 3 + _map * 2 ? 2 + _map / 2 + Mode : 0;
			foe.Place = i == 0 ? new(-159,4) : new(62 + i % 4 * 107, (i % 2 == 0 ? 1 : -1) * (40 + i * 13));
			foe.Attack = 0.9f;
			Paint(foe.Art, foe.Place, i % 2 == 0 ? new(1,0.56f,0.44f) : Accent * 0.76f, foe.Life > 0);
		}
		_offering = true; _relicPoint = new(-256,-6); _relic.Transform.Position = _relicPoint; _relic.SetVisible(true);
		_guide.SetVisible(_map < 4);
		foreach (var packet in _spells) Stop(packet);
	}

	protected override void Simulate()
	{
		if (Edge(258)) ShowRing(!_menu);
		if (_menu)
		{
			int choice = Edge(265) || Edge(87) ? 0 : Edge(262) || Edge(68) ? 1 : Edge(264) || Edge(83) ? 2 : Edge(263) || Edge(65) ? 3 : -1;
			if (choice >= 0) _ringChoice = choice;
			for (int i = 0; i < _ringNodes.Length; i++) _ringNodes[i].SetColor(i == _ringChoice ? Accent : Secondary * 0.54f);
			if (Edge(257) || Edge(32)) InvokeRing();
			Status(2, $"ESSENCE {_essence}   TONIC {_tonics}");
			return;
		}
		_time += Step; _hint -= Step; _slash -= Step;
		if (Edge(81))
		{
			for (int i = 0; i < _party.Length; i++)
			{
				_lead = (_lead + 1) % _party.Length;
				if (_party[_lead].Life > 0) break;
			}
			_swaps++; Sound("Tap", 0.24f);
		}
		var leader = _party[_lead];
		Vector2 motion = Unit(Drive());
		if (motion != Vector2.Zero) leader.Aim = motion;
		leader.Place = Vector2.Clamp(leader.Place + motion * (233 * Step), new(-531,-215), new(544,215));
		if (Edge(69) && Near(leader.Place, new(-448,43), 113))
		{
			_dialogs++;
			Notice(_map == 1 ? "GARDENER  THE SEED OPENS THE ROOT ARCH" : "GARDENER  KEEP THE THREE LANTERNS LIT");
			Sound("Tap", 0.29f);
		}
		if (_offering && Near(leader.Place, _relicPoint, 34))
		{
			_offering = false; _relic.SetVisible(false); _spores++; _essence++; _taken++; Notice("LUMEN SEED FOUND"); Sound("Start");
		}
		for (int i = 0; i < _party.Length; i++)
		{
			var ally = _party[i];
			ally.Stamina = Math.Min(100, ally.Stamina + Step * 28); ally.Cooldown -= Step; ally.Grace -= Step;
			ally.Art.Entity.SetVisible(ally.Life > 0);
			if (ally.Life <= 0) continue;
			if (i != _lead)
			{
				Vector2 offset = leader.Place + new Vector2(-48 - i * 17, i % 2 == 0 ? 37 : -40) - ally.Place;
				if (offset.LengthSquared() > 17 * 17) ally.Place += Unit(offset) * Math.Min(198 * Step, offset.Length());
				foreach (var foe in _foes)
				{
					if (foe.Life <= 0 || !Near(ally.Place, foe.Place, 59)) continue;
					ally.Aim = Unit(foe.Place - ally.Place);
					Strike(ally, false);
					break;
				}
			}
			else if (Fire) Strike(ally, true);
			ally.Art.Entity.Transform.Position = ally.Place;
			ally.Art.FlipX = ally.Aim.X < 0;
		}
		foreach (var foe in _foes)
		{
			if (foe.Life <= 0) continue;
			var nearest = _party.Where(ally => ally.Life > 0).MinBy(ally => Vector2.DistanceSquared(foe.Place, ally.Place));
			if (nearest is null) { Finish("LANTERNS LOST"); return; }
			var chase = nearest.Place - foe.Place;
			if (chase.LengthSquared() < 310 * 310 && chase.LengthSquared() > 24 * 24) foe.Place += Unit(chase) * ((60 + 17 * _map) * Step);
			foe.Art.Entity.Transform.Position = foe.Place;
			if ((foe.Attack -= Step) > 0 || nearest.Grace > 0 || !Near(nearest.Place, foe.Place, 30)) continue;
			foe.Attack = 0.72f; nearest.Grace = 0.85f; nearest.Life--; Sound("Miss", 0.41f);
		}
		foreach (var packet in _spells)
		{
			if (packet.Life <= 0) continue;
			Move(packet);
			foreach (var foe in _foes)
			{
				if (foe.Life <= 0 || !SweptNear(packet.Previous, packet.Position, foe.Place, 33)) continue;
				Damage(foe, packet.Power); Stop(packet); break;
			}
		}
		if (leader.Life <= 0)
		{
			int available = Array.FindIndex(_party, ally => ally.Life > 0);
			if (available < 0) { Finish("LANTERNS LOST"); return; }
			_lead = available;
		}
		bool gate = !_offering && _foes.All(foe => foe.Life <= 0);
		_gate.GetComponent<SpriteRenderer>()!.SetColor(gate ? Secondary : Accent * 0.41f);
		if (leader.Place.X > 524 && MathF.Abs(leader.Place.Y) < 70 && gate)
		{
			if (_map == Places.Length) Finish("ROOT VAULT RESTORED");
			else { Sound("Clear"); EnterGarden(); }
		}
		_burst.SetVisible(_slash > 0);
		if (_hint <= 0) _message.Text = "";
		float width = Math.Max(1, 170 * leader.Stamina / 100);
		_meter.SetRegion(Vector2.Zero, Vector2.One, new(width, 5));
		_meter.Entity.Transform.Position = new(-506 + width / 2,265);
		Status(0, $"{Names[_lead]}   STAMINA {leader.Stamina:00}");
		Status(1, $"PARTY {_party[0].Life}-{_party[1].Life}-{_party[2].Life}");
		Status(2, $"SEEDS {_spores}/4   FOES {_foes.Count(foe => foe.Life > 0):00}");
	}

	private void Strike(Ally ally, bool hero)
	{
		if (ally.Cooldown > 0 || ally.Stamina < 23) return;
		ally.Stamina -= 23; ally.Cooldown = hero ? 0.36f : 0.69f;
		if (hero)
		{
			_swings++; _slash = 0.11f;
			Vector2 point = ally.Place + ally.Aim * 32;
			_burst.Transform.State = new() { Position = point, Rotation = MathF.Atan2(ally.Aim.Y, ally.Aim.X) * 180 / MathF.PI, Scale = Vector2.One };
			Sound("Tap", 0.25f);
		}
		foreach (var foe in _foes)
		{
			if (foe.Life <= 0 || !Near(foe.Place, ally.Place + ally.Aim * 32, 38)) continue;
			Damage(foe, 1); if (!hero) _aid++; break;
		}
	}
	private void Damage(Foe foe, int damage)
	{
		foe.Life -= damage; _hits++;
		if (foe.Life <= 0) { foe.Art.Entity.SetVisible(false); _essence = Math.Min(9, _essence + 1); Sound("Break", 0.31f); }
	}
	private void ShowRing(bool open)
	{
		_menu = open;
		if (open) { _opens++; Prompt("POINT A DIRECTION   ENTER CAST   TAB CLOSE"); }
		else Prompt(Controls + "   P PAUSE");
		for (int i = 0; i < _ringArt.Length; i++)
		{
			_ringArt[i].SetVisible(open); _ringNodes[i].Entity.SetVisible(open); _ringText[i].Entity.SetVisible(open);
		}
		_ringCenter.Entity.SetVisible(open);
	}
	private void InvokeRing()
	{
		if (_ringChoice == 3 && _tonics <= 0 || _ringChoice != 3 && _essence <= 0)
		{
			Notice("RING RESOURCE EMPTY"); ShowRing(false); return;
		}
		if (_ringChoice == 3) { _tonics--; _party[_lead].Life = 7; }
		else
		{
			_essence--;
			if (_ringChoice == 0) foreach (var ally in _party) ally.Life = Math.Min(7, ally.Life + 2);
			if (_ringChoice == 1) Launch(_spells, _party[_lead].Place, _party[_lead].Aim * 574, 1.6f, 0, 3, Secondary);
			if (_ringChoice == 2) foreach (var ally in _party) { ally.Stamina = 100; ally.Grace = 1.7f; }
		}
		_orders++; Notice(Commands[_ringChoice] + " CAST"); Sound("Clear", 0.42f);
		ShowRing(false);
	}
	private void Notice(string text) { _hint = 2.7f; _message.Text = text; }
	protected override object Snapshot() => new { Map = _map, Party = _party.Length, Dialogues = _dialogs, Rings = _opens, Spells = _orders, Swings = _swings, Hits = _hits, Assist = _aid, Seeds = _taken, Swaps = _swaps };
}
