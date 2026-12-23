using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class SandCommand : TierFourGame
{
	private const int W = 29, H = 17, Capacity = 182;
	private const float Pitch = 29;
	private static readonly Vector2 Field = new(-569, -245);
	private const int Depot = 8 * W + 4, Resource = 11 * W + 9, RivalBase = 8 * W + 24;
	private readonly bool[] _walkable = new bool[W * H], _visible = new bool[W * H], _known = new bool[W * H];
	private readonly byte[] _ground = new byte[W * H], _ore = new byte[W * H], _painted = new byte[W * H];
	private readonly SpriteRenderer[] _board = new SpriteRenderer[W * H];
	private readonly UnitAgent[] _units = new UnitAgent[Capacity];
	private readonly GridFlowField _toOre = new(W, H), _toDepot = new(W, H), _opposition = new(W, H);
	private readonly GridFlowField[] _orders = [new(W,H), new(W,H), new(W,H), new(W,H), new(W,H), new(W,H)];
	private readonly int[] _orderGoals = new int[6], _formationCells = new int[145];
	private readonly List<Facility> _facilities = [];
	private readonly Entity[] _rubberBand = new Entity[4];
	private readonly Entity[] _selectMarkers = new Entity[Capacity];
	private readonly Queue<int> _training = new();
	private SpriteRenderer _aim = null!, _buildGhost = null!;
	private TextRenderer _briefing = null!, _command = null!;
	private SpriteRenderer _rival = null!;
	private Vector2 _dragFrom, _pointer;
	private float _pulse, _spawn, _train, _revealTime, _message, _elapsed;
	private int _mission, _funds, _core, _enemyHull, _marked, _order = -1, _orderSlot, _build, _loaded, _resources, _ordersGiven, _hired, _raids, _walks, _knownCells, _hits;
	private bool _drag, _selectDown, _auto, _showFog = true;
	private sealed class UnitAgent(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public int Cell, Team, Kind, Hull, Cargo, Order, Destination;
		public float Ready, Fire;
		public bool Selected, Assault, Shown, Marked;
	}
	private sealed class Facility(SpriteRenderer art, int cell, int kind)
	{
		public readonly SpriteRenderer Art = art;
		public readonly int Cell = cell, Kind = kind;
		public int Hull = kind == 1 ? 18 : 25;
		public float Attack;
	}
	protected override string Title => "Sand Command";
	protected override string Subtitle => "AMBER BASIN OPERATIONS";
	protected override string Brief => "HARVEST SILICATE / BUILD THE FRONT / BREACH THE RIVAL DEPOT";
	protected override string Controls => "DRAG SELECT   RIGHT CLICK ORDER   B TOWER   R YARD   T TRAIN   H HARVEST";
	protected override string[] Modes => ["BASIN CAMPAIGN", "SIEGE CAMPAIGN"];
	protected override Vector3 Accent => new(0.99f, 0.80f, 0.45f);
	protected override Vector3 Secondary => new(0.50f, 0.88f, 0.80f);
	private static Vector2 Point(int cell) => Field + new Vector2(cell % W + 0.5f, cell / W + 0.5f) * Pitch;
	private static int Cell(Vector2 pixel)
	{
		int x = (int)MathF.Floor((pixel.X - Field.X) / Pitch), y = (int)MathF.Floor((pixel.Y - Field.Y) / Pitch);
		return (uint)x < W && (uint)y < H ? y * W + x : -1;
	}
	private static int Distance(int a, int b) => Math.Abs(a % W - b % W) + Math.Abs(a / W - b / W);

	protected override void Build()
	{
		Rect("Operations map", -148, 1, 852, 502, new(0.11f, 0.08f, 0.08f), 3);
		Rect("Operations console", 426, 1, 313, 502, new(0.10f, 0.12f, 0.14f), 4);
		Label("Command deck", "BASIN COMMAND", 426, 212, 23, Accent);
		Label("Harvest controls", "H SEND HARVESTERS", 426, 157, 14, Secondary);
		Label("Build controls", "B TURRET  65\nR YARD    95", 426, 116, 15, Paper);
		Label("Train controls", "T TRAIN SCOUT  40\nY TRAIN HAULER 55", 426, 48, 15, Paper);
		Label("Selection controls", "DRAG SELECT\nRIGHT CLICK ORDER\nA SELECT SQUAD", 426, -34, 14, Secondary);
		_briefing = Label("Battle intelligence", "", 426, -123, 15, Paper);
		_command = Label("Command result", "", 426, -192, 13, Accent);
		for (int i = 0; i < _board.Length; i++)
		{
			var at = Point(i);
			_board[i] = Rect("Dune cell", at.X, at.Y, 28.5f, 28.5f, Accent, 6);
		}
		for (int i = 0; i < _units.Length; i++)
		{
			var art = Piece("Basin unit", i % 2 == 0 ? 1 : 3, Vector2.Zero, new(29), Accent, 15);
			art.Entity.SetVisible(false); _units[i] = new(art);
			_selectMarkers[i] = Rect("Unit selection", 0, 0, 21, 3, Secondary, 14).Entity;
			_selectMarkers[i].SetVisible(false);
		}
		for (int i = 0; i < _rubberBand.Length; i++)
		{
			_rubberBand[i] = Rect("Drag selection edge", 0, 0, 2, 2, Secondary, 50).Entity;
			_rubberBand[i].SetVisible(false);
		}
		_aim = Piece("Group move marker", 0, Vector2.Zero, new(10), Secondary, 11);
		_buildGhost = Piece("Planned facility", 2, Vector2.Zero, new(29), Secondary, 22);
		_rival = Piece("Amber rival depot", 2, Point(RivalBase), new(60), new(1, 0.49f, 0.41f), 16);
		NewBasin();
	}
	private void NewBasin()
	{
		_mission++; _funds = Mode == 0 ? 270 : 210; _core = 63; _enemyHull = 132 + _mission * 35;
		_marked = 0; _order = -1; _orderSlot = 0; _auto = true; _spawn = 8.8f; _train = 0; _elapsed = 0;
		_training.Clear(); _build = 0;
		foreach (var facility in _facilities) facility.Art.Entity.Destroy();
		_facilities.Clear();
		Array.Clear(_known); Array.Clear(_visible); Array.Fill(_painted, byte.MaxValue);
		for (int i = 0; i < _units.Length; i++)
		{
			var unit = _units[i]; unit.Hull = 0; unit.Shown = unit.Marked = false;
			unit.Art.Entity.SetVisible(false); _selectMarkers[i].SetVisible(false);
		}
		for (int i = 0; i < _ground.Length; i++)
		{
			int x = i % W, y = i / W;
			bool ridge = (x is 13 or 14 && y is >= 3 and <= 14 && y is not (7 or 8 or 12)) || (x + y * 7 + _mission * 3) % 39 == 3 && x is > 5 and < 24 && y is not (8 or 11);
			_ground[i] = (byte)(ridge ? 1 : 0);
			_ore[i] = (byte)(Distance(i, Resource) < 3 || Distance(i, 4 * W + 22) < 3 ? 120 : 0);
			_walkable[i] = !ridge;
		}
		_walkable[Depot] = _walkable[Resource] = _walkable[RivalBase] = true;
		_facilities.Add(new(Piece("Basin refinery", 2, Point(Depot), new(49), Secondary, 13), Depot, 3));
		_facilities.Add(new(Piece("Vehicle assembly yard", 2, Point(Depot - W), new(34), Secondary * 0.78f, 13), Depot - W, 2));
		for (int i = 0; i < 4; i++) Spawn(0, 1, Depot + i % 2 + (i / 2) * W);
		for (int i = 0; i < 17; i++) Spawn(0, 0, Depot - 1 + i % 4 + (i / 4 - 1) * W);
		for (int i = 0; i < 29 + _mission * 7; i++) Spawn(1, 0, RivalBase - 3 + i % 6 + (i / 6 - 3) * W, i % 3 == 0);
		_toOre.Build(_walkable, Resource); _toDepot.Build(_walkable, Depot); _opposition.Build(_walkable, Depot);
		Reveal();
		Notice("REFINERY AND YARD ONLINE");
	}
	protected override void Simulate()
	{
		_elapsed += Step;
		if (Edge(72)) { _auto = !_auto; Notice(_auto ? "HARVESTERS ACTIVE" : "HARVESTERS HOLD"); }
		if (Edge(65)) SelectArmy();
		if (Edge(66)) _build = _build == 1 ? 0 : 1;
		if (Edge(82)) _build = _build == 2 ? 0 : 2;
		if (Edge(84)) QueueUnit(0);
		if (Edge(89)) QueueUnit(1);
		if (Edge(258)) { _showFog = !_showFog; Notice(_showFog ? "FOG DISPLAY LIVE" : "CHART VIEW"); Array.Fill(_painted, byte.MaxValue); }
		ReadPointer();
		_message -= Step;
		if (_message <= 0) _command.Text = "";
		if ((_spawn -= Step) <= 0)
		{
			_spawn = Mode == 0 ? 4.7f : 2.9f;
			for (int i = 0; i < 8 + _mission; i++) if (Spawn(1, 0, RivalBase + i % 3 + (i / 3) * W, true)) _raids++;
		}
		if (_training.TryPeek(out int kind) && (_train -= Step) <= 0)
		{
			if (Spawn(0, kind, Depot + 1)) { _training.Dequeue(); _hired++; Notice(kind == 0 ? "SCOUT READY" : "HAULER READY"); Sound("Hit", 0.21f); }
			_train = 1.25f;
		}
		if ((_pulse += Step) >= 0.074f)
		{
			float delta = _pulse; _pulse = 0;
			foreach (var unit in _units) if (unit.Hull > 0) Advance(unit, delta);
			foreach (var facility in _facilities) UpdateFacility(facility, delta);
		}
		if ((_revealTime += Step) >= 0.12f) { _revealTime = 0; Reveal(); }
		DrawMap();
		_rival.Entity.SetVisible(_visible[RivalBase] || !_showFog && _known[RivalBase]);
		_rival.SetColor(new Vector3(1, 0.49f, 0.41f) * (_visible[RivalBase] ? 1 : 0.43f));
		if (_core <= 0) Finish("REFINERY CAPTURED");
		else if (_enemyHull <= 0)
		{
			if (_mission == 3) Finish("AMBER BASIN SECURED"); else { Sound("Clear"); NewBasin(); }
		}
		_briefing.Text = $"SELECTED {_marked:00}\nQUEUE {_training.Count}  SILICATE {_resources:000}\nHOSTILE CORE {(_known[RivalBase] ? $"{_enemyHull:000}" : "---")}";
		Status(0, $"BASIN {_mission} / 3   CORE {Math.Max(0,_core):00}");
		Status(1, $"CREDITS {_funds:0000}");
		Status(2, $"CREW {_units.Count(unit => unit.Hull > 0 && unit.Team == 0):00}");
	}
	private void ReadPointer()
	{
		_pointer = Input.PointerPosition;
		int cell = Cell(_pointer);
		bool down = Input.GetMouseButton(0);
		if (down && !_selectDown)
		{
			_dragFrom = _pointer; _drag = cell >= 0 && _build == 0;
			if (cell >= 0 && _build != 0) BuildAt(cell);
		}
		if (!down && _selectDown && _drag) { SelectArea(_dragFrom, _pointer); _drag = false; }
		_selectDown = down;
		if (MouseEdge(1) && cell >= 0 && _marked > 0)
		{
			int slot = _orderSlot % _orders.Length;
			if (_walkable[cell] && _orders[slot].Build(_walkable, cell))
			{
				_order = cell; _ordersGiven++; _orderSlot++;
				_orderGoals[slot] = cell;
				int destinations = BuildFormation(cell), assigned = 0;
				foreach (var unit in _units)
				{
					if (unit.Hull <= 0 || unit.Team != 0) continue;
					if (unit.Selected) { unit.Order = slot; unit.Destination = _formationCells[assigned++ % destinations]; }
					else if (unit.Order == slot) unit.Order = -1;
				}
				Notice("GROUP ORDER SET"); Sound("Tap", 0.31f);
			}
			else Notice("RIDGE BLOCKS THAT CELL");
		}
		Paint(_aim, _order >= 0 ? Point(_order) : Vector2.Zero, Secondary, _order >= 0);
		Paint(_buildGhost, cell >= 0 ? Point(cell) : Vector2.Zero, cell >= 0 && _visible[cell] ? Secondary : Accent, _build > 0 && cell >= 0);
		DrawBand();
	}
	private int BuildFormation(int center)
	{
		int x = center % W, y = center / W, count = 0;
		for (int radius = 0; radius <= 8; radius++)
		for (int dy = -radius; dy <= radius; dy++)
		for (int dx = -radius; dx <= radius; dx++)
		{
			if (Math.Abs(dx) + Math.Abs(dy) != radius || (uint)(x + dx) >= W || (uint)(y + dy) >= H) continue;
			int cell = (y + dy) * W + x + dx;
			if (_walkable[cell]) _formationCells[count++] = cell;
		}
		return count;
	}
	private int FormationStep(UnitAgent unit)
	{
		if (unit.Cell == unit.Destination) return unit.Cell;
		int slot = unit.Order, goal = _orderGoals[slot];
		if (Distance(unit.Cell, goal) > 8) return _orders[slot].Next(unit.Cell);
		int distance = Distance(unit.Cell, unit.Destination), x = unit.Cell % W;
		ReadOnlySpan<int> adjacent = [x > 0 ? unit.Cell - 1 : -1, x + 1 < W ? unit.Cell + 1 : -1, unit.Cell - W, unit.Cell + W];
		foreach (int candidate in adjacent)
			if ((uint)candidate < _walkable.Length && _walkable[candidate] && Distance(candidate, unit.Destination) < distance) return candidate;
		return _orders[slot].Next(unit.Cell);
	}
	private void DrawBand()
	{
		var a = Vector2.Min(_dragFrom, _pointer); var b = Vector2.Max(_dragFrom, _pointer);
		float w = Math.Max(2, b.X - a.X), h = Math.Max(2, b.Y - a.Y), cx = (a.X + b.X) / 2, cy = (a.Y + b.Y) / 2;
		foreach (var edge in _rubberBand) edge.SetVisible(_drag);
		if (!_drag) return;
		_rubberBand[0].Transform.State = new() { Position = new(cx, a.Y), Scale = new(w / 2, 1) };
		_rubberBand[1].Transform.State = new() { Position = new(cx, b.Y), Scale = new(w / 2, 1) };
		_rubberBand[2].Transform.State = new() { Position = new(a.X, cy), Scale = new(1, h / 2) };
		_rubberBand[3].Transform.State = new() { Position = new(b.X, cy), Scale = new(1, h / 2) };
	}
	private void SelectArea(Vector2 from, Vector2 to)
	{
		Vector2 low = Vector2.Min(from, to), high = Vector2.Max(from, to);
		bool single = Near(from, to, 12);
		_marked = 0;
		float best = 24 * 24; UnitAgent? closest = null;
		foreach (var unit in _units)
		{
			unit.Selected = false;
			if (unit.Hull <= 0 || unit.Team != 0) continue;
			Vector2 position = unit.Art.Entity.Transform.Position;
			if (single)
			{
				float squared = Vector2.DistanceSquared(position, to);
				if (squared < best) { best = squared; closest = unit; }
			}
			else if (position.X >= low.X && position.Y >= low.Y && position.X <= high.X && position.Y <= high.Y)
			{
				unit.Selected = true; _marked++;
			}
		}
		if (closest is not null) { closest.Selected = true; _marked = 1; }
	}
	private void SelectArmy()
	{
		_marked = 0;
		foreach (var unit in _units)
		{
			unit.Selected = unit.Hull > 0 && unit.Team == 0 && unit.Kind == 0;
			if (unit.Selected) _marked++;
		}
	}
	private void BuildAt(int cell)
	{
		int cost = _build == 1 ? 65 : 95;
		if (!_visible[cell] || !_walkable[cell] || _facilities.Any(mark => mark.Cell == cell) || _funds < cost)
		{
			Notice("SITE OR FUNDS UNAVAILABLE"); return;
		}
		_funds -= cost;
		_facilities.Add(new(Piece(_build == 1 ? "Basin watch turret" : "Vehicle yard", 2, Point(cell), new(35), Secondary, 13), cell, _build));
		_build = 0; _loaded++; Notice("FACILITY BUILT"); Sound("Start");
	}
	private void QueueUnit(int kind)
	{
		int cost = kind == 0 ? 40 : 55;
		if (_funds < cost || _training.Count >= 8 || !_facilities.Any(building => building.Kind == 2 && building.Hull > 0))
		{
			Notice("YARD OR CREDITS UNAVAILABLE"); return;
		}
		_funds -= cost; _training.Enqueue(kind); if (_training.Count == 1) _train = 0.91f;
		Notice("TRAINING QUEUED"); Sound("Tap", 0.24f);
	}
	private bool Spawn(int side, int kind, int cell, bool assault = false)
	{
		foreach (var unit in _units)
		{
			if (unit.Hull > 0) continue;
			unit.Cell = cell; unit.Team = side; unit.Kind = kind; unit.Cargo = 0;
			unit.Hull = kind == 1 ? 12 : 9; unit.Ready = 0; unit.Fire = 0; unit.Selected = false; unit.Order = -1; unit.Assault = assault;
			unit.Art.SetRegion(Vector2.Zero, Vector2.One, new(kind == 1 ? 28 : 20, kind == 1 ? 26 : 17));
			unit.Art.Entity.Transform.Position = Point(cell);
			unit.Art.SetColor(side == 0 ? kind == 1 ? Accent : Secondary : new(1, 0.50f, 0.42f));
			unit.Shown = side == 0; unit.Art.Entity.SetVisible(unit.Shown); return true;
		}
		return false;
	}
	private void Advance(UnitAgent unit, float delta)
	{
		unit.Ready -= delta; unit.Fire -= delta;
		int team = unit.Team;
		if (unit.Kind == 1 && team == 0 && _auto && unit.Order < 0)
		{
			if (unit.Cargo == 0 && unit.Cell == Resource)
			{
				unit.Cargo = 24;
				int remaining = _ore[Resource];
				if (remaining > 8) _ore[Resource] = (byte)(remaining - 8);
			}
			if (unit.Cargo > 0 && unit.Cell == Depot)
			{
				_funds += unit.Cargo; _resources += unit.Cargo; unit.Cargo = 0;
			}
		}
		if (unit.Fire <= 0 && unit.Kind == 0)
		{
			UnitAgent? target = null;
			int closest = 4;
			foreach (var foe in _units)
			{
				if (foe.Hull <= 0 || foe.Team == team) continue;
				int distance = Distance(foe.Cell, unit.Cell);
				if (distance >= closest) continue;
				target = foe; closest = distance;
			}
			if (target is not null)
			{
				target.Hull--; unit.Fire = 0.47f; _hits++;
				return;
			}
			if (team == 0 && Distance(unit.Cell, RivalBase) <= 3) { _enemyHull--; unit.Fire = 0.34f; }
			if (team == 1 && Distance(unit.Cell, Depot) <= 2) { _core--; unit.Fire = 0.69f; }
		}
		if (unit.Ready > 0) return;
		int next = unit.Order >= 0 ? FormationStep(unit) : team == 1 ? unit.Assault && _elapsed > 7 ? _opposition.Next(unit.Cell) : -1
			: unit.Kind == 1 && _auto ? (unit.Cargo == 0 ? _toOre : _toDepot).Next(unit.Cell) : -1;
		if (next == unit.Cell) { unit.Order = -1; return; }
		if (next < 0) return;
		unit.Cell = next; unit.Ready = unit.Kind == 1 ? 0.139f : 0.142f + team * 0.052f; _walks++;
	}
	private void UpdateFacility(Facility building, float delta)
	{
		if (building.Kind != 1 || building.Hull <= 0 || (building.Attack -= delta) > 0) return;
		foreach (var enemy in _units)
		{
			if (enemy.Team == 0 || enemy.Hull <= 0 || Distance(enemy.Cell, building.Cell) > 5) continue;
			enemy.Hull -= 2; building.Attack = 0.36f; _hits++;
			break;
		}
	}
	private void Reveal()
	{
		Array.Clear(_visible);
		foreach (var facility in _facilities) if (facility.Hull > 0) RevealAt(facility.Cell, 5);
		foreach (var unit in _units) if (unit.Hull > 0 && unit.Team == 0) RevealAt(unit.Cell, unit.Kind == 1 ? 3 : 5);
		_knownCells = 0;
		for (int i = 0; i < _known.Length; i++) { _known[i] |= _visible[i]; if (_known[i]) _knownCells++; }
	}
	private void RevealAt(int cell, int radius)
	{
		int cx = cell % W, cy = cell / W;
		for (int y = Math.Max(0, cy - radius); y <= Math.Min(H - 1, cy + radius); y++)
		for (int x = Math.Max(0, cx - radius); x <= Math.Min(W - 1, cx + radius); x++)
			if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius) _visible[y * W + x] = true;
	}
	private void DrawMap()
	{
		for (int i = 0; i < _board.Length; i++)
		{
			byte light = (byte)(_visible[i] ? 2 : _known[i] ? 1 : 0);
			if (_painted[i] == light) continue;
			_painted[i] = light;
			Vector3 tint = _ground[i] == 1 ? new(0.63f, 0.42f, 0.29f) : _ore[i] > 0 ? new(0.38f, 0.70f, 0.65f) : new(0.52f, 0.38f, 0.24f);
			float fog = light == 2 || !_showFog && light == 1 ? 1 : light == 1 ? 0.55f : 0.21f;
			_board[i].SetColor(tint * (fog * (0.86f + i % 5 * 0.032f)));
		}
		for (int i = 0; i < _units.Length; i++)
		{
			var unit = _units[i];
			bool visible = unit.Hull > 0 && (unit.Team == 0 || _visible[unit.Cell]);
			bool marker = visible && unit.Selected;
			if (marker != unit.Marked) { unit.Marked = marker; _selectMarkers[i].SetVisible(marker); }
			if (visible != unit.Shown) { unit.Shown = visible; unit.Art.Entity.SetVisible(visible); }
			if (!visible) continue;
			Vector2 offset = new((i % 5 - 2) * 3.1f, (i % 7 - 3) * 2.5f);
			Vector2 position = Vector2.Lerp(unit.Art.Entity.Transform.Position, Point(unit.Cell) + offset, 12 * Step);
			unit.Art.Entity.Transform.Position = position;
			if (marker) _selectMarkers[i].Transform.Position = position + new Vector2(0, -12);
		}
	}
	private void Notice(string message) { _message = 2.25f; _command.Text = message; }
	protected override object Snapshot() => new { Site = _mission, Funds = _funds, Selected = _marked, Orders = _ordersGiven, Facilities = _loaded, Trained = _hired, Harvest = _resources, Revealed = _knownCells, Steps = _walks, Hits = _hits, Raids = _raids };
}
