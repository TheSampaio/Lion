using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class CryptDelvers : TierThreeGame
{
	private const int Walls = 14;
	private static readonly int[][] Keys = [[65,68,87,83,32], [263,262,265,264,257], [74,76,73,75,85], [70,72,84,71,89]];
	private readonly Crawler[] _crowd = new Crawler[80];
	private readonly Orb[] _orbs = new Orb[24];
	private readonly Entity[] _hearths = new Entity[5], _food = new Entity[4];
	private readonly Vector2[] _foodPoints = new Vector2[4], _hearthPoints = new Vector2[5];
	private readonly bool[] _ration = new bool[4];
	private readonly int[] _health = new int[5];
	private readonly int[] _casts = new int[4];
	private Delver[] _party = [];
	private Entity _camera, _key, _door, _portal;
	private Vector2 _gatePoint, _keyPoint, _exit;
	private int _depth, _keys, _opened, _spawned, _hits, _meals;
	private float _spawnTime, _hazard;
	private bool _available, _unsealed;

	private sealed class Delver(SpriteRenderer art, int controls)
	{
		public readonly SpriteRenderer Art = art;
		public readonly int Controls = controls;
		public Vector2 Position, Aim = Vector2.UnitX;
		public float FireTime, Grace;
		public int Life;
	}
	private sealed class Crawler(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Position;
		public float Age;
		public bool Active;
	}
	private sealed class Orb(Entity art)
	{
		public readonly Entity Art = art;
		public Vector2 Position, Speed;
		public float Age;
	}

	protected override string Title => "Crypt Delvers";
	protected override string Subtitle => "LANTERN ORDER EXPEDITION";
	protected override string Brief => "TAKE KEYS / BREAK SPAWN ALTARS / REACH THE LIFT";
	protected override string Controls => Mode == 0 ? "WASD MOVE   SPACE CAST" : "P1 WASD SPACE   P2 ARROWS ENTER   P3 IJKL U   P4 TFGH Y";
	protected override string[] Modes => ["ONE DELVER", "LOCAL PAIR", "FOUR DELVERS"];
	protected override Vector3 Accent => new(1, 0.78f, 0.50f);
	protected override Vector3 Secondary => new(0.76f, 0.64f, 1);

	protected override void Build()
	{
		_camera = AttachInterfaceToCamera();
		Rect("Dungeon status band", 0, 308, 1280, 48, new(0.066f, 0.063f, 0.107f), 116).Entity.SetParent(_camera, false);
		Rect("Dungeon control band", 0, -320, 1280, 45, new(0.066f, 0.063f, 0.107f), 116).Entity.SetParent(_camera, false);
		Rect("Crypt floor", 0, 0, 1780, 1060, new(0.13f, 0.12f, 0.20f), 0);
		for (int x = -850; x <= 850; x += 80) Rect("Floor joint", x, 0, 2, 1060, Secondary * 0.18f, 1);
		for (int y = -505; y <= 505; y += 64) Rect("Floor joint", 0, y, 1780, 2, Secondary * 0.14f, 1);
		Wall("West wall", new(-885, 0), new(30, 1060));
		Wall("East wall", new(885, 0), new(30, 1060));
		Wall("North wall", new(0, 520), new(1760, 30));
		Wall("South wall", new(0, -520), new(1760, 30));
		Wall("Vault partition", new(90, 233), new(29, 574));
		Wall("Vault partition", new(90, -369), new(29, 294));
		Wall("Inlet masonry", new(-475, 175), new(260, 42));
		Wall("Ossuary bench", new(455, -180), new(306, 42));
		Wall("Ossuary bench", new(543, 278), new(237, 36));
		for (int i = 0; i < _hearths.Length; i++)
		{
			_hearthPoints[i] = new(i < 2 ? -500 + i * 275 : 370 + (i - 2) * 162, i % 2 == 0 ? 140 - i * 20 : -310 + i * 33);
			_hearths[i] = Piece("Rift altar", 2, _hearthPoints[i], new(58), Secondary, 8).Entity;
		}
		for (int i = 0; i < _food.Length; i++)
		{
			_foodPoints[i] = new(-403 + i * 303, i % 2 == 0 ? -109 : 213);
			_food[i] = Piece("Ration", 0, _foodPoints[i], new(21), new(0.56f, 1, 0.60f), 9).Entity;
		}
		_keyPoint = new(-214, -116); _gatePoint = new(90, -137); _exit = new(773, 374);
		_key = Piece("Archive key", 0, _keyPoint, new(31), Accent, 11).Entity;
		_door = Wall("Sun vault lock", _gatePoint, new(28, 175), Accent * 0.72f);
		_portal = Piece("Descent lift", 2, _exit, new(80), new(0.47f, 0.95f, 0.83f), 6).Entity;
		Vector3[] colors = [Accent, Secondary, new(0.52f, 0.96f, 0.74f), new(1, 0.61f, 0.71f)];
		_party = new Delver[Mode == 0 ? 1 : Mode == 1 ? 2 : 4];
		for (int i = 0; i < _party.Length; i++)
			_party[i] = new(Piece("Lantern delver", 1, Vector2.Zero, new(44), colors[i], 15), i);
		for (int i = 0; i < _crowd.Length; i++)
			_crowd[i] = new(Piece("Crypt crawler", 3, Vector2.Zero, new(31), Secondary, 10));
		for (int i = 0; i < _orbs.Length; i++)
			_orbs[i] = new(Rect("Lantern bolt", 0, 0, 13, 7, Accent, 16).Entity);
		NextDepth();
	}
	private Entity Wall(string name, Vector2 point, Vector2 size, Vector3? color = null)
	{
		var art = Rect(name, point.X, point.Y, size.X, size.Y, color ?? Secondary * 0.35f, 5);
		Box(art.Entity, size, BodyType.Static, layer: Walls, mask: 0);
		return art.Entity;
	}
	private void NextDepth()
	{
		_depth++; _keys = 0; _available = true; _unsealed = false; _hazard = 0; _spawnTime = 0.3f;
		_key.SetVisible(true); _door.SetEnabled(true); _portal.SetVisible(false);
		for (int i = 0; i < _party.Length; i++)
		{
			var hero = _party[i];
			hero.Position = new(-365, -115 - i * 39);
			hero.Aim = Vector2.UnitX; hero.Life = 9; hero.Grace = 0.8f;
			hero.Art.Entity.SetVisible(true);
		}
		foreach (var enemy in _crowd) { enemy.Active = false; enemy.Art.Entity.SetVisible(false); }
		foreach (var orb in _orbs) { orb.Age = 0; orb.Art.SetVisible(false); }
		for (int i = 0; i < _hearths.Length; i++) { _health[i] = 3 + _depth; _hearths[i].SetVisible(true); }
		for (int i = 0; i < _ration.Length; i++) { _ration[i] = true; _food[i].SetVisible(true); }
	}
	protected override void Simulate()
	{
		Vector2 center = Vector2.Zero;
		int living = 0;
		foreach (var delver in _party)
		{
			if (delver.Life == 0) continue;
			MoveDelver(delver); center += delver.Position; living++;
		}
		if (living == 0) { Finish("LANTERNS EXTINGUISHED"); return; }
		Vector2 target = Vector2.Clamp(center / living, new(-272, -190), new(272, 190));
		_camera.Transform.Position = Vector2.Lerp(_camera.Transform.Position, target, Step * 6);
		if ((_spawnTime -= Step) <= 0)
		{
			_spawnTime = 0.55f - _depth * 0.075f;
			for (int i = 0; i < _health.Length; i++) if (_health[i] > 0) Spawn(i);
		}
		foreach (var orb in _orbs) UpdateOrb(orb);
		foreach (var crawler in _crowd) if (crawler.Active) AdvanceCrawler(crawler);
		_hazard += Step;
		if (_hazard > 25) { _hazard = 0; Sound("Miss", 0.30f); }
		bool ready = _unsealed && _health.All(value => value == 0);
		_portal.SetVisible(ready);
		if (ready && _party.Any(delver => delver.Life > 0 && Near(delver.Position, _exit, 51)))
		{
			if (_depth == 3) Finish("LANTERN ORDER VICTORIOUS");
			else { Sound("Clear"); NextDepth(); }
		}
		Status(0, $"VAULT {_depth} / 3   CREW {living}");
		Status(1, $"KEYS {_keys}   ALTARS {_health.Count(value => value > 0)}");
		Status(2, ready ? "LIFT OPEN" : $"VITALITY {_party.Sum(hero => hero.Life):00}");
	}
	private Vector2 TryMove(Vector2 position, Vector2 delta, float radius)
	{
		if (delta.X != 0 && !World.CastCircle(position, radius, new(delta.X, 0), out _, layers: 1u << Walls)) position.X += delta.X;
		if (delta.Y != 0 && !World.CastCircle(position, radius, new(0, delta.Y), out _, layers: 1u << Walls)) position.Y += delta.Y;
		return position;
	}
	private void MoveDelver(Delver delver)
	{
		var keys = Keys[delver.Controls];
		var direction = new Vector2((Key(keys[1]) ? 1 : 0) - (Key(keys[0]) ? 1 : 0), (Key(keys[2]) ? 1 : 0) - (Key(keys[3]) ? 1 : 0));
		if (direction != Vector2.Zero) delver.Aim = Unit(direction);
		delver.Position = TryMove(delver.Position, Unit(direction) * (233 * Step), 15);
		delver.Art.Entity.Transform.Position = delver.Position; delver.Art.FlipX = delver.Aim.X < 0;
		delver.Grace -= Step;
		if ((delver.FireTime -= Step) <= 0 && Key(keys[4]))
		{
			foreach (var orb in _orbs)
			{
				if (orb.Age > 0) continue;
				orb.Age = 0.72f; orb.Position = delver.Position + delver.Aim * 22; orb.Speed = delver.Aim * 650;
				orb.Art.SetVisible(true); delver.FireTime = 0.19f; _casts[delver.Controls]++; Sound("Tap", 0.22f); break;
			}
		}
		if (_available && Near(delver.Position, _keyPoint, 32))
		{
			_available = false; _keys++; _key.SetVisible(false); Sound("Start");
		}
		if (!_unsealed && _keys > 0 && Near(delver.Position, _gatePoint, 61))
		{
			_unsealed = true; _keys--; _opened++; _door.SetEnabled(false); Sound("Clear");
		}
		for (int i = 0; i < _food.Length; i++)
		{
			if (!_ration[i] || delver.Life == 9 || !Near(delver.Position, _foodPoints[i], 29)) continue;
			_ration[i] = false; _food[i].SetVisible(false); delver.Life = Math.Min(9, delver.Life + 3); _meals++; Sound("Hit");
		}
	}
	private void Spawn(int hearth)
	{
		foreach (var crawler in _crowd)
		{
			if (crawler.Active) continue;
			crawler.Position = _hearthPoints[hearth] + new Vector2((_spawned % 3 - 1) * 18, (_spawned % 5 - 2) * 13);
			crawler.Art.Entity.SetVisible(true); crawler.Art.Entity.Transform.Position = crawler.Position; crawler.Active = true;
			crawler.Age = 0; _spawned++; return;
		}
	}
	private void AdvanceCrawler(Crawler crawler)
	{
		crawler.Age += Step;
		Delver? target = null;
		float best = float.PositiveInfinity;
		foreach (var hero in _party)
		{
			float distance = Vector2.DistanceSquared(hero.Position, crawler.Position);
			if (hero.Life > 0 && distance < best) { target = hero; best = distance; }
		}
		if (target is null) return;
		var delta = Unit(target.Position - crawler.Position) * ((63 + _depth * 9) * Step);
		var moved = TryMove(crawler.Position, delta, 12);
		if (moved == crawler.Position)
			moved = TryMove(crawler.Position, new Vector2(-delta.Y, delta.X), 12);
		crawler.Position = moved;
		crawler.Art.Entity.Transform.Position = moved;
		if (best < 28 * 28 && target.Grace <= 0)
		{
			target.Life--; target.Grace = 1.1f; target.Art.Entity.SetVisible(target.Life > 0); Sound("Miss");
		}
	}
	private void UpdateOrb(Orb orb)
	{
		if (orb.Age <= 0) return;
		orb.Age -= Step;
		var delta = orb.Speed * Step;
		if (World.CastCircle(orb.Position, 5, delta, out _, layers: 1u << Walls)) orb.Age = 0;
		orb.Position += delta;
		if (orb.Age > 0)
		{
			for (int i = 0; i < _health.Length; i++)
			{
				if (_health[i] <= 0 || !Near(orb.Position, _hearthPoints[i], 37)) continue;
				_health[i]--; _hearths[i].SetVisible(_health[i] > 0); orb.Age = 0; _hits++; Sound("Break", 0.34f); break;
			}
		}
		if (orb.Age > 0)
		{
			foreach (var crawler in _crowd)
			{
				if (!crawler.Active || !Near(orb.Position, crawler.Position, 23)) continue;
				crawler.Active = false; crawler.Art.Entity.SetVisible(false); orb.Age = 0; _hits++; Sound("Hit", 0.24f); break;
			}
		}
		orb.Art.SetVisible(orb.Age > 0);
		orb.Art.Transform.Position = orb.Position;
	}
	protected override object Snapshot() => new { Vault = _depth, Spawned = _spawned, Opened = _opened, Keys = _keys, Meals = _meals, Hits = _hits, Crew = _party.Length, Casters = _casts.Count(count => count > 0), Camera = _camera.Transform.Position.X };
}
