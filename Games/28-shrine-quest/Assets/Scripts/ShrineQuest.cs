using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class ShrineQuest : TierThreeGame
{
	private const int East = 0, West = 1, North = 2, South = 3;
	private static readonly string[] Names =
	[
		"REED SHORE", "LANTERN CROSSING", "SILVER ORCHARD",
		"WATCH GARDEN", "CROWN ATRIUM", "MONSOON TEMPLE",
		"DRIFT ARCH", "SUNKEN VESTIBULE", "GLASS CATACOMB",
		"SUN VAULT", "ECHO HALL", "HEART SANCTUM"
	];
	private static readonly int[,] Exits =
	{
		{1,-1,3,-1}, {2,0,4,-1}, {-1,1,5,-1},
		{4,-1,6,0}, {5,3,7,1}, {-1,4,8,2},
		{7,-1,-1,3}, {8,6,9,4}, {-1,7,-1,5},
		{10,-1,-1,7}, {11,9,-1,-1}, {-1,10,-1,-1}
	};
	private static readonly int[] ItemRooms = [0, 2, 6, 8, 9, 11];
	private static readonly string[] Items = ["REED SIGIL", "SUN KEY", "MOON KEY", "TIDE CHARM", "LUMEN EDGE", "SHRINE HEART"];
	private readonly SpriteRenderer[] _walls = new SpriteRenderer[8], _stones = new SpriteRenderer[15], _exits = new SpriteRenderer[4], _chart = new SpriteRenderer[12];
	private readonly Guardian[] _guardians = new Guardian[6];
	private readonly bool[] _dead = new bool[72];
	private SpriteRenderer _traveler = null!, _treasure = null!;
	private Entity _blade;
	private TextRenderer _roomLabel = null!, _itemLabel = null!;
	private Vector2 _place, _aim = Vector2.UnitX, _itemPoint;
	private int _room, _life, _inventory, _visited, _taken, _kills, _swings, _entries, _saves, _blocked, _restored;
	private float _strike, _recovery, _protected, _doorCooldown, _notice;
	private sealed class Guardian(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Point;
		public int Health;
	}
	private sealed record Save(int Room, int Life, int Inventory, int Visited, bool[] Defeated);

	protected override string Title => "Shrine Quest";
	protected override string Subtitle => "KEEPER OF THE MONSOON SHRINES";
	protected override string Brief => "EXPLORE TWELVE ROOMS / FIND BOTH KEYS / RESTORE THE HEART";
	protected override string Controls => "WASD MOVE   SPACE BLADE   F SAVE";
	protected override string[] Modes => ["NEW PILGRIMAGE", "CONTINUE JOURNEY"];
	protected override Vector3 Accent => new(1, 0.87f, 0.55f);
	protected override Vector3 Secondary => new(0.57f, 0.93f, 0.76f);

	protected override void Build()
	{
		Rect("Mosaic floor", 0, -7, 1072, 487, new(0.12f, 0.27f, 0.25f), 0);
		for (int y = -217; y <= 234; y += 48) Rect("Mosaic horizontal", 0, y, 1046, 2, Secondary * 0.27f, 1);
		for (int x = -507; x <= 535; x += 67) Rect("Mosaic vertical", x, -4, 2, 472, Secondary * 0.24f, 1);
		for (int i = 0; i < _walls.Length; i++)
		{
			bool horizontal = i < 4;
			float x = horizontal ? (i % 2 == 0 ? -296 : 296) : i < 6 ? -534 : 534;
			float y = horizontal ? i < 2 ? 234 : -234 : i % 2 == 0 ? 152 : -152;
			_walls[i] = Rect("Wall gallery", x, y, horizontal ? 478 : 20, horizontal ? 18 : 167, Secondary * 0.49f, 4);
		}
		Vector2[] doors = [new(533, 0), new(-533, 0), new(0, 232), new(0, -232)];
		for (int i = 0; i < doors.Length; i++)
			_exits[i] = Piece("Room arch", 2, doors[i], i < 2 ? new(30, 77) : new(103, 26), Accent, 6);
		for (int i = 0; i < _stones.Length; i++) _stones[i] = Piece("Shrine pillars", 2, Vector2.Zero, new(38), Accent, 6);
		for (int i = 0; i < _guardians.Length; i++) _guardians[i] = new(Piece("Monsoon sentinel", 3, Vector2.Zero, new(42), Secondary, 11));
		for (int i = 0; i < _chart.Length; i++) _chart[i] = Rect("Travel chart room", 466 + (i % 6) * 14, 260 + i / 6 * 13, 10, 9, Secondary, 18);
		_treasure = Piece("Shrine relic", 0, Vector2.Zero, new(31), Accent, 13);
		_traveler = Piece("Pilgrim", 1, Vector2.Zero, new(46), Paper, 20);
		_blade = Rect("Lumen slash", 0, 0, 61, 12, Accent, 21).Entity; _blade.SetVisible(false);
		_roomLabel = Label("Room caption", "", 0, 268, 17, Accent);
		_itemLabel = Label("Pickup message", "", 0, -268, 15, Secondary);
		_life = 7;
		var save = Mode == 1 ? LoadProfile<Save>("ShrineQuest", "journey.json") : null;
		if (save is { Room: >= 0 and < 12, Life: > 0, Defeated.Length: 72 })
		{
			_room = save.Room; _life = Math.Clamp(save.Life, 1, 7); _inventory = save.Inventory & 63;
			_visited = save.Visited & 4095; save.Defeated.CopyTo(_dead, 0); _restored++;
		}
		Enter(_room, _room == 0 ? new(-387, 0) : Vector2.Zero);
	}
	private void Enter(int room, Vector2 place)
	{
		_entries++; _room = room; _place = place; _visited |= 1 << room; _doorCooldown = 0.52f;
		_protected = 0.68f; _notice = 0;
		_roomLabel.Text = Names[room];
		for (int i = 0; i < _walls.Length; i++) _walls[i].SetColor((room < 9 ? Secondary : new Vector3(0.80f, 0.69f, 1)) * 0.48f);
		for (int i = 0; i < _exits.Length; i++)
		{
			int target = Exits[room, i];
			_exits[i].SetColor(target < 0 ? new(0.31f, 0.43f, 0.46f) : Locked(target) ? new(0.77f, 0.44f, 0.41f) : Accent);
		}
		var random = new Random(18821 + room * 117);
		for (int i = 0; i < _stones.Length; i++)
		{
			Vector2 position = new(random.Next(-440, 444), (i % 2 == 0 ? -1 : 1) * random.Next(59, 193));
			Paint(_stones[i], position, Secondary * (0.36f + (i % 4) * 0.10f), i < 5 + room % 7);
		}
		for (int i = 0; i < _guardians.Length; i++)
		{
			var guard = _guardians[i];
			guard.Health = i < (room == 0 ? 2 : room == 11 ? 6 : 3 + room % 3) && !_dead[room * 6 + i] ? 1 + room / 6 : 0;
			guard.Point = new((i % 3 - 1) * 173 + 130, (i % 2 == 0 ? 1 : -1) * (91 + i * 13));
			Paint(guard.Art, guard.Point, i % 2 == 0 ? Secondary : new(1, 0.58f, 0.50f), guard.Health > 0);
		}
		_itemPoint = room == 0 ? new(-210, 0) : new(126, 29);
		UpdateItem();
	}
	private bool Locked(int target) => target switch
	{
		4 => (_inventory & 1) == 0,
		9 => (_inventory & 6) != 6,
		11 => (_inventory & 16) == 0,
		_ => false
	};
	private void UpdateItem()
	{
		int relic = Array.IndexOf(ItemRooms, _room);
		bool enabled = relic >= 0 && (_inventory & (1 << relic)) == 0 && (_room != 11 || _guardians.All(guard => guard.Health <= 0));
		Paint(_treasure, _itemPoint, Accent, enabled);
	}
	protected override void Simulate()
	{
		_strike -= Step; _recovery -= Step; _protected -= Step; _doorCooldown -= Step; _notice -= Step;
		var direction = Unit(Drive());
		if (direction != Vector2.Zero) _aim = direction;
		if (direction.X != 0) _traveler.FlipX = direction.X < 0;
		var proposed = _place + direction * (252 * Step);
		if (Math.Abs(proposed.Y) < 49 || Math.Abs(proposed.X) < 69 || Math.Abs(proposed.X) < 508 && Math.Abs(proposed.Y) < 219)
			_place = proposed;
		WalkThroughDoor();
		_place = Vector2.Clamp(_place, new(-547, -245), new(547, 245));
		_traveler.Entity.Transform.Position = _place;
		if (Edge(32) && _recovery <= 0)
		{
			_strike = 0.15f; _recovery = 0.32f; _swings++; Sound("Tap", 0.30f);
			foreach (var guard in _guardians)
			{
				if (guard.Health <= 0 || !Near(guard.Point, _place + _aim * 35, (_inventory & 16) != 0 ? 75 : 54)) continue;
				guard.Health--; Sound("Hit", 0.31f);
				if (guard.Health == 0)
				{
					guard.Art.Entity.SetVisible(false); _kills++; _dead[_room * 6 + Array.IndexOf(_guardians, guard)] = true;
				}
				else guard.Point += _aim * 54;
			}
		}
		_blade.SetVisible(_strike > 0);
		_blade.Transform.State = new() { Position = _place + _aim * 43, Rotation = MathF.Atan2(_aim.Y, _aim.X) * 180 / MathF.PI, Scale = Vector2.One };
		foreach (var guard in _guardians)
		{
			if (guard.Health <= 0) continue;
			var offset = Unit(_place - guard.Point);
			guard.Point += offset * ((43 + _room * 5) * Step);
			guard.Art.Entity.Transform.Position = guard.Point;
			if (_protected > 0 || !Near(guard.Point, _place, 32)) continue;
			_protected = 1.35f; _life--; _place -= offset * 34; Sound("Miss");
			if (_life == 0) { Finish("PILGRIMAGE ENDED"); return; }
		}
		UpdateItem();
		int item = Array.IndexOf(ItemRooms, _room);
		if (item >= 0 && (_inventory & (1 << item)) == 0 && Near(_place, _itemPoint, 34)
			&& (_room != 11 || _guardians.All(guard => guard.Health <= 0)))
		{
			_inventory |= 1 << item; _taken++; ShowNotice(Items[item] + " ACQUIRED"); Sound("Start");
			if (item == 3) _life = 7;
			if (item == 5) { Persist(); Finish("MONSOON SHRINES RESTORED"); }
		}
		if (Edge(70)) Persist();
		if (_notice <= 0) _itemLabel.Text = "";
		for (int i = 0; i < _chart.Length; i++)
			_chart[i].SetColor(i == _room ? Accent : (_visited & (1 << i)) != 0 ? Secondary * 0.75f : Secondary * 0.22f);
		Status(0, $"VITALITY {_life} / 7");
		Status(1, $"RELICS {System.Numerics.BitOperations.PopCount((uint)_inventory)} / 6");
		Status(2, $"SENTINELS {_kills:00}");
	}
	private void WalkThroughDoor()
	{
		int direction = _place.X > 523 && Math.Abs(_place.Y) < 51 ? East : _place.X < -523 && Math.Abs(_place.Y) < 51 ? West
			: _place.Y > 230 && Math.Abs(_place.X) < 69 ? North : _place.Y < -230 && Math.Abs(_place.X) < 69 ? South : -1;
		if (direction < 0 || _doorCooldown > 0) return;
		int target = Exits[_room, direction];
		if (target < 0 || Locked(target))
		{
			_place = Vector2.Clamp(_place, new(-513, -220), new(513, 220)); _doorCooldown = 0.5f;
			if (target >= 0) { _blocked++; ShowNotice(target == 9 ? "SUN AND MOON KEYS REQUIRED" : "SHRINE RELIC REQUIRED"); }
			return;
		}
		Vector2 start = direction switch { East => new(-469, 0), West => new(469, 0), North => new(0, -188), _ => new(0, 188) };
		Enter(target, start); Sound("Tap", 0.45f);
	}
	private void Persist()
	{
		if (SaveProfile("ShrineQuest", "journey.json", new Save(_room, _life, _inventory, _visited, _dead))) { _saves++; ShowNotice("JOURNEY SAVED"); }
		else ShowNotice("SAVE FAILED  F RETRY");
	}
	private void ShowNotice(string text) { _notice = 2.3f; _itemLabel.Text = text; }
	protected override object Snapshot() => new { Room = _room, Entries = _entries, Pickups = _taken, Inventory = _inventory, Saves = _saves, Restored = _restored, Blocks = _blocked, Swings = _swings };
}
