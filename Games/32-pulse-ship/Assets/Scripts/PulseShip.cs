using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class PulseShip : TierFourGame
{
	private const int CoreLayer = 23;
	private sealed class Organ(SpriteRenderer art, RigidBody2D body, Vector2 offset)
	{
		public readonly SpriteRenderer Art = art;
		public readonly RigidBody2D Body = body;
		public readonly Vector2 Offset = offset;
		public int Armor;
	}
	private readonly Organ[] _organs = new Organ[7];
	private Packet[] _shots = [];
	private SpriteRenderer _ship = null!, _pod = null!, _chargeBar = null!;
	private Entity _carapace;
	private Vector2 _position = new(-412, 0), _podAt, _host;
	private bool _held, _detached;
	private float _charge, _time, _wave, _grace, _returning;
	private int _sector, _hull, _charged, _fired, _splits, _hits, _blocked, _parts, _casts;

	protected override string Title => "Pulse Ship";
	protected override string Subtitle => "MERCURY TRENCH SIEGE";
	protected override string Brief => "CHARGE A PULSE / DETACH THE SHIELD / STRIP THE CARAPACE";
	protected override string Controls => "WASD STEER   HOLD SPACE CHARGE   RELEASE FIRE   X TOGGLE POD";
	protected override string[] Modes => ["TRENCH PATROL", "HARD PRESSURE"];
	protected override Vector3 Accent => new(1, 0.59f, 0.50f);
	protected override Vector3 Secondary => new(0.49f, 0.96f, 0.94f);

	protected override void Build()
	{
		_ship = Piece("Mercury gunship", 1, _position, new(69, 52), Paper, 22);
		_pod = Piece("Detachable shield pod", 0, _position, new(34), Secondary, 22);
		BuildCarapace();
		Vector2[] offsets = [new(-18,0),new(-90,106),new(76,137),new(135,65),new(135,-69),new(68,-136),new(-87,-104)];
		for (int i = 0; i < _organs.Length; i++)
		{
			float radius = i == 0 ? 48 : 27 + i % 2 * 6;
			var art = Piece(i == 0 ? "Trench core" : "Armor lobe", i == 0 ? 0 : 3, Vector2.Zero, new(radius * 2.35f), Accent, 14);
			var body = art.Entity.AddComponent<RigidBody2D>(b => b.Configure(BodyType.Kinematic, true));
			art.Entity.AddComponent<CircleCollider2D>(c => { c.Configure(radius); c.Layer = CoreLayer; c.CollidesWith = 0; });
			_organs[i] = new(art, body, offsets[i]);
		}
		_shots = BuildPackets(114);
		Rect("Charge rail", -371, -258, 204, 12, Secondary * 0.29f, 12);
		_chargeBar = Rect("Pulse charge", -471, -258, 2, 10, Secondary, 13);
		Label("Charge indicator", "PULSE CHARGE", -371, -280, 12, Secondary);
		_hull = Mode == 0 ? 8 : 5;
		NextHost();
	}

	private void BuildCarapace()
	{
		_carapace = Piece("Trench carapace", 2, new(365, 0), new(312, 425), new(0.55f, 0.37f, 0.55f), 4).Entity;
		for (int i = -4; i <= 4; i++)
		{
			Rect("Pressure striation", 0, i * 53, 1140, 2, Accent * 0.16f, -4);
			Piece("Reactor shelf", 2, new(-524 + i * 19, i * 49), new(70, 25), Secondary * 0.20f, 2);
		}
		_podAt = _position + new Vector2(58, 0);
	}
	private void NextHost()
	{
		_sector++; _wave = 0.65f; _time = 0; _grace = 1.0f;
		foreach (var packet in _shots) Stop(packet);
		for (int i = 0; i < _organs.Length; i++)
		{
			var organ = _organs[i]; organ.Armor = i == 0 ? 13 + _sector * 4 : 3 + _sector;
			organ.Art.Entity.SetEnabled(true);
		}
	}
	protected override void Simulate()
	{
		_time += Step; _wave -= Step; _grace -= Step;
		_position = Vector2.Clamp(_position + Unit(Drive()) * (302 * Step), new(-527, -221), new(210, 221));
		_ship.Entity.Transform.Position = _position;
		_host = new(322 + MathF.Cos(_time * 1.19f) * 37, MathF.Sin(_time * 0.82f) * (41 + _sector * 11));
		_carapace.Transform.Position = _host + new Vector2(42, 0);
		for (int i = 0; i < _organs.Length; i++)
		{
			var organ = _organs[i];
			if (organ.Armor <= 0) continue;
			organ.Body.SetPosition(_host + organ.Offset);
			organ.Art.SetColor(i == 0 && _organs.Count(other => other.Armor > 0) > 4 ? Secondary * 0.59f : Accent * (0.68f + organ.Armor * 0.016f));
		}
		if (Edge(88))
		{
			_detached = !_detached; _returning = 0; _splits++;
			Sound("Start");
		}
		_returning += Step;
		Vector2 podTarget = _detached ? new(Math.Min(213, _position.X + 207), _position.Y + MathF.Sin(_returning * 5) * 46)
			: _position + new Vector2(54, 0);
		_podAt = Vector2.Lerp(_podAt, podTarget, 8.4f * Step);
		_pod.Entity.Transform.Position = _podAt;
		float size = _detached ? 42 : 34;
		_pod.SetRegion(Vector2.Zero, Vector2.One, new(size));
		if (Fire)
		{
			_held = true; _charge = Math.Min(1.14f, _charge + Step);
		}
		else if (_held)
		{
			_held = false; _fired++;
			int harm = _charge >= 0.72f ? 5 : _charge > 0.29f ? 3 : 1;
			if (harm >= 3) _charged++;
			Launch(_shots, _position + new Vector2(40, 0), new(755 + harm * 22, 0), 1.6f, 0, harm, Secondary);
			Launch(_shots, _podAt + new Vector2(13, 0), new(713, _detached ? 42 : -41), 1.23f, 0, 1, Paper);
			_charge = 0; Sound(harm >= 3 ? "Clear" : "Tap", 0.39f);
		}
		float bar = MathF.Max(2, _charge / 1.14f * 200);
		_chargeBar.SetRegion(Vector2.Zero, Vector2.One, new(bar, 10));
		_chargeBar.Entity.Transform.Position = new(-471 + bar * 0.5f, -258);
		if (_wave <= 0)
		{
			_wave = Mode == 0 ? 0.66f : 0.47f;
			Vector2 emitter = _host + new Vector2(-95, MathF.Sin(_time) * 105);
			Vector2 speed = Unit(_position - emitter) * (250 + 30 * _sector);
			for (int side = -1; side <= 1; side++) Launch(_shots, emitter, speed + new Vector2(0, side * 98), 3.2f, 1, 1, Accent);
		}
		foreach (var packet in _shots)
		{
			if (packet.Life <= 0) continue;
			Move(packet);
			if (packet.Side == 0)
			{
				_casts++;
				if (!World.CastCircle(packet.Previous, 4 + packet.Power, packet.Position - packet.Previous, out var impact, layers: 1u << CoreLayer)) continue;
				var organ = Array.Find(_organs, item => item.Art.Entity == impact.Entity);
				if (organ is null || organ.Armor <= 0) continue;
				bool armored = organ == _organs[0] && _organs.Count(other => other.Armor > 0) > 4;
				if (!armored)
				{
					organ.Armor -= packet.Power; _hits++;
					if (organ.Armor <= 0) { organ.Art.Entity.SetEnabled(false); _parts++; Sound("Break", 0.4f); }
				}
				else Sound("Tap", 0.18f);
				Stop(packet);
			}
			else if (SweptNear(packet.Previous, packet.Position, _podAt, _detached ? 35 : 26))
			{
				Stop(packet); _blocked++; Sound("Hit", 0.22f);
			}
			else if (_grace <= 0 && SweptNear(packet.Previous, packet.Position, _position, 26))
			{
				Stop(packet); _grace = 1.0f; _hull--; Sound("Miss");
				if (_hull <= 0) { Finish("MERCURY SIGNAL LOST"); return; }
			}
		}
		if (_organs[0].Armor <= 0)
		{
			if (_sector == 3) Finish("TRENCH SECURED"); else { Sound("Clear"); NextHost(); }
		}
		Status(0, $"HOST {_sector} / 3   HULL {_hull}");
		Status(1, $"LOBE {_organs.Count(item => item.Armor > 0)}   HITS {_hits:00}");
		Status(2, _detached ? "POD FREE" : "POD DOCKED");
	}

	protected override object Snapshot() => new { Sector = _sector, Charged = _charged, Shots = _fired, Detachments = _splits, Detached = _detached, Hits = _hits, Blocked = _blocked, Parts = _parts, Casts = _casts };
}
