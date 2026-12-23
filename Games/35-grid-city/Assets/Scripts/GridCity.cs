using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class GridCity : TierFourGame
{
	private const int W = 26, H = 16, Empty = 0, Road = 1, Home = 2, Shop = 3, Works = 4, Plant = 5, Park = 6, Water = 8;
	private static readonly Vector2 Origin = new(-558, -234);
	private const float Pitch = 32;
	private static readonly string[] Tools = ["ROAD", "HOUSING", "MARKET", "WORKS", "POWER", "PARK", "CLEAR"];
	private static readonly int[] Prices = [9, 34, 47, 60, 124, 22, 5];
	private static readonly Vector3[] Colors = [new(0.19f,0.31f,0.30f),new(0.41f,0.48f,0.50f),new(0.54f,0.93f,0.60f),new(0.43f,0.74f,0.98f),new(0.93f,0.67f,0.47f),new(0.97f,0.86f,0.46f),new(0.44f,0.80f,0.53f),new(0.38f,0.24f,0.23f),new(0.23f,0.55f,0.63f)];
	private readonly byte[] _cells = new byte[W * H], _density = new byte[W * H];
	private readonly bool[] _power = new bool[W * H];
	private readonly int[] _queue = new int[W * H], _history = new int[18];
	private readonly int[] _painted = new int[W * H];
	private readonly SpriteRenderer[] _ground = new SpriteRenderer[W * H], _buildings = new SpriteRenderer[W * H], _graph = new SpriteRenderer[18], _buttons = new SpriteRenderer[7];
	private readonly TextRenderer[] _legend = new TextRenderer[7];
	private TextRenderer _notice = null!, _ledger = null!, _cashflow = null!;
	private Entity _cursor;
	private int _selected = 1, _cursorCell = 9 * W + 9, _cash, _population, _powered, _month, _built, _growth, _income, _spend, _storms, _saves, _restored, _goal;
	private float _beat, _repeat, _message;
	private Vector2 _lastPointer;
	private bool _faster;
	private sealed record Save(byte[] Cells, byte[] Density, int Funds, int Month, int[] History);

	protected override string Title => "Grid City";
	protected override string Subtitle => "HARBOR DISTRICT PLANNER";
	protected override string Brief => "CONNECT ROADS AND POWER / GROW A WORKING HARBOR";
	protected override string Controls => "CLICK BUILD   1-7 TOOLS   F SAVE   X STORM DRILL   TAB SPEED";
	protected override string[] Modes => ["NEW DISTRICT", "CONTINUE DISTRICT", "LEAN BUDGET"];
	protected override Vector3 Accent => new(0.69f, 0.94f, 0.61f);
	protected override Vector3 Secondary => new(0.53f, 0.78f, 0.99f);

	private static Vector2 Point(int cell) => Origin + new Vector2(cell % W + 0.5f, cell / W + 0.5f) * Pitch;
	private static bool CellAt(Vector2 pointer, out int cell)
	{
		int x = (int)MathF.Floor((pointer.X - Origin.X) / Pitch);
		int y = (int)MathF.Floor((pointer.Y - Origin.Y) / Pitch);
		cell = y * W + x;
		return (uint)x < W && (uint)y < H;
	}

	protected override void Build()
	{
		Rect("Planning board", -142, 22, 846, 523, new(0.07f, 0.14f, 0.17f), 2);
		Rect("Ledger", 430, 14, 334, 530, new(0.075f, 0.124f, 0.18f), 4);
		Label("Tool heading", "ZONING TOOLS", 428, 240, 19, Secondary);
		for (int i = 0; i < Tools.Length; i++)
		{
			float y = 203 - i * 30;
			_buttons[i] = Rect("Zoning tool", 427, y, 262, 26, Secondary * 0.26f, 5);
			_legend[i] = Label("Tool cost", $"{i + 1}  {Tools[i]}  {Prices[i]}", 426, y, 14, Paper);
		}
		Label("Ledger heading", "MONTHLY LEDGER", 427, -30, 17, Secondary);
		_ledger = Label("Ledger totals", "", 427, -62, 14, Paper);
		_cashflow = Label("Cashflow", "", 427, -89, 13, Dim);
		Label("Population chart", "POPULATION HISTORY", 425, -223, 13, Secondary);
		for (int i = 0; i < _graph.Length; i++)
			_graph[i] = Rect("Population bar", 301 + i * 14, -190, 10, 1, Accent, 10);
		_notice = Label("Planner notice", "", -133, -263, 15, Accent);
		for (int i = 0; i < _cells.Length; i++)
		{
			var point = Point(i);
			_ground[i] = Rect("Planning cell", point.X, point.Y, 31, 31, Colors[Empty], 6);
			_buildings[i] = Piece("City block", 1, point, new(25), Accent, 9);
		}
		_cursor = Rect("Planning cursor", Point(_cursorCell).X, Point(_cursorCell).Y, 31, 31, Secondary * 0.66f, 7).Entity;
		_cash = Mode == 2 ? 550 : 820;
		_goal = Mode == 2 ? 720 : 480;
		_month = 1;
		Array.Fill(_painted, -1);
		for (int i = 0; i < _cells.Length; i++)
		{
			int x = i % W, y = i / W;
			if (x <= 1 + (y % 5 == 0 ? 1 : 0) || y == 0 && x < 13) _cells[i] = Water;
			else if (y == 8 && x is >= 3 and <= 19 || x == 8 && y is >= 5 and <= 12
				|| y == 6 && x is >= 8 and <= 16 || x == 16 && y is >= 6 and <= 11) _cells[i] = Road;
		}
		_cells[8 * W + 4] = Plant;
		_cells[9 * W + 7] = Home; _cells[9 * W + 10] = Shop;
		_cells[7 * W + 13] = Park; _cells[7 * W + 14] = Works;
		_cells[7 * W + 6] = Home;
		_cells[10 * W + 7] = Home; _cells[11 * W + 9] = Home; _cells[12 * W + 9] = Park;
		_cells[9 * W + 14] = Shop; _cells[9 * W + 15] = Home; _cells[7 * W + 17] = Works;
		_cells[9 * W + 17] = Home; _cells[5 * W + 13] = Shop; _cells[5 * W + 15] = Works;
		for (int i = 0; i < _cells.Length; i++)
			if (_cells[i] is Home or Shop or Works) _density[i] = (byte)(i % 4);
		if (Mode == 1 && LoadProfile<Save>("GridCity", "district.json") is { Cells.Length: W*H, Density.Length: W*H, History.Length: 18 } saved
			&& saved.Cells.All(cell => cell is < 7 or Water) && saved.Density.All(value => value <= 7))
		{
			saved.Cells.CopyTo(_cells, 0); saved.Density.CopyTo(_density, 0); saved.History.CopyTo(_history, 0);
			_cash = Math.Clamp(saved.Funds, 0, 999999); _month = Math.Clamp(saved.Month, 1, 99999); _restored++;
		}
		MeasureCity();
		for (int i = 0; i < _cells.Length; i++) Draw(i);
		_lastPointer = Input.PointerPosition;
	}
	protected override void Simulate()
	{
		_repeat -= Step; _message -= Step;
		if (Edge(258)) { _faster = !_faster; Notice(_faster ? "FAST SIMULATION" : "NORMAL SIMULATION"); }
		if (Edge(88)) Disaster();
		if (Edge(70)) Persist();
		for (int i = 0; i < Tools.Length; i++) if (Edge(49 + i)) _selected = i;
		var pointer = Input.PointerPosition;
		if (pointer != _lastPointer && CellAt(pointer, out int hover)) _cursorCell = hover;
		_lastPointer = pointer;
		Vector2 drive = Drive();
		if (drive != Vector2.Zero && _repeat <= 0)
		{
			int x = Math.Clamp(_cursorCell % W + Math.Sign(drive.X), 0, W - 1), y = Math.Clamp(_cursorCell / W + Math.Sign(drive.Y), 0, H - 1);
			_cursorCell = y * W + x; _repeat = 0.14f;
		}
		_cursor.Transform.Position = Point(_cursorCell);
		if (MouseEdge(0))
		{
			if (CellAt(pointer, out int cell)) Place(cell);
			else if (pointer.X is > 295 and < 566)
			{
				int tool = (int)MathF.Floor((218 - pointer.Y) / 30);
				if ((uint)tool < Tools.Length) _selected = tool;
			}
		}
		if (MouseEdge(1) && CellAt(pointer, out int cut)) BuildTile(cut, Empty, Prices[^1]);
		if (Edge(32)) Place(_cursorCell);
		if ((_beat += Step) >= (_faster ? 0.54f : 1.72f))
		{
			_beat = 0; _month++; Develop();
		}
		for (int i = 0; i < _buttons.Length; i++) _buttons[i].SetColor(i == _selected ? Secondary * 0.51f : Secondary * 0.24f);
		Status(0, $"MONTH {_month:000}   FUNDS {_cash:0000}");
		Status(1, $"RESIDENTS {_population:000} / {_goal}");
		Status(2, $"POWERED {_powered:000}   {(_faster ? "FAST" : "LIVE")}");
		_ledger.Text = $"TAX {_income:000}   MAINT {_spend:00}";
		_cashflow.Text = $"NET {_income - _spend:+0;-0;0}   ZONES {_cells.Count(value => value is Home or Shop or Works):000}";
		if (_message <= 0) _notice.Text = "";
		if (_population >= _goal && _cash >= 350 && _month >= 14) { Persist(); Finish("HARBOR CHARTER EARNED"); }
		if (_cash <= 0 && _income < _spend) Finish("DISTRICT INSOLVENT");
	}

	private void Place(int cell) => BuildTile(cell, _selected == 6 ? Empty : _selected + 1, Prices[_selected]);
	private void BuildTile(int cell, int kind, int cost)
	{
		if (_cells[cell] == Water || _cells[cell] == kind) return;
		if (_cash < cost) { Notice("INSUFFICIENT FUNDS"); return; }
		_cells[cell] = (byte)kind; _density[cell] = 0; _cash -= cost; _built++;
		MeasureCity();
		for (int i = 0; i < _cells.Length; i++) Draw(i);
		Sound("Tap", 0.30f);
	}
	private int Neighbor(int cell, int side) => side switch
	{
		0 => cell % W > 0 ? cell - 1 : -1,
		1 => cell % W + 1 < W ? cell + 1 : -1,
		2 => cell >= W ? cell - W : -1,
		_ => cell + W < _cells.Length ? cell + W : -1
	};
	private bool HasRoad(int cell)
	{
		for (int side = 0; side < 4; side++)
		{
			int neighbor = Neighbor(cell, side);
			if (neighbor >= 0 && _cells[neighbor] == Road) return true;
		}
		return false;
	}
	private void MeasureCity()
	{
		Array.Clear(_power);
		int tail = 0;
		for (int cell = 0; cell < _cells.Length; cell++)
		{
			if (_cells[cell] != Plant) continue;
			_power[cell] = true; _queue[tail++] = cell;
		}
		for (int head = 0; head < tail; head++)
		for (int side = 0; side < 4; side++)
		{
			int neighbor = Neighbor(_queue[head], side);
			if (neighbor < 0 || _power[neighbor] || _cells[neighbor] is Empty or Water) continue;
			_power[neighbor] = true; _queue[tail++] = neighbor;
		}
		_powered = 0; _population = 0; _income = 4; _spend = 0;
		for (int i = 0; i < _cells.Length; i++)
		{
			int cell = _cells[i];
			if (cell == Plant) _spend += 5;
			if (cell == Road && i % 5 == 0) _spend++;
			if (cell is not (Home or Shop or Works)) continue;
			if (_power[i]) _powered++;
			if (cell == Home) _population += _density[i] * 12;
			_income += _density[i] * (cell == Works ? 4 : cell == Shop ? 3 : 2);
		}
	}
	private void Develop()
	{
		for (int i = 0; i < _cells.Length; i++)
		{
			if (_cells[i] is not (Home or Shop or Works)) continue;
			if (_power[i] && HasRoad(i) && _density[i] < 7 && (_month + i) % 3 != 0) { _density[i]++; _growth++; }
			else if ((!_power[i] || !HasRoad(i)) && _density[i] > 0 && _month % 2 == 0) _density[i]--;
			Draw(i);
		}
		MeasureCity();
		_cash = Math.Clamp(_cash + _income - _spend, 0, 999999);
		Array.Copy(_history, 1, _history, 0, _history.Length - 1); _history[^1] = _population;
		for (int i = 0; i < _graph.Length; i++)
		{
			float height = 1 + Math.Clamp(_history[i] / (float)_goal * 84, 0, 84);
			_graph[i].SetRegion(Vector2.Zero, Vector2.One, new(10, height));
			_graph[i].Entity.Transform.Position = new(301 + i * 14, -201 + height / 2);
		}
		if (_month % 23 == 0) Disaster();
	}
	private void Draw(int i)
	{
		int cell = _cells[i];
		int state = cell | (_density[i] << 4) | (_power[i] ? 128 : 0);
		if (_painted[i] == state) return;
		_painted[i] = state;
		Vector3 tint = Colors[cell] * (cell is Home or Shop or Works ? _power[i] ? 0.72f : 0.40f : 1);
		_ground[i].SetColor(tint * (0.87f + i % 4 * 0.035f));
		bool building = cell is Home or Shop or Works or Plant or Park;
		var sprite = _buildings[i];
		sprite.Entity.SetVisible(building);
		if (!building) return;
		sprite.SetRegion(Vector2.Zero, Vector2.One, new(13 + _density[i] * 2, 15 + _density[i] * 2));
		sprite.SetColor(Colors[cell] * (_power[i] || cell == Park ? 1 : 0.57f));
	}
	private void Disaster()
	{
		_storms++;
		for (int i = (_month + _storms) % 19; i < _cells.Length; i += 19)
		{
			if (_density[i] > 0) { _density[i]--; Draw(i); }
		}
		_cash = Math.Max(0, _cash - 21);
		MeasureCity(); Notice("STORM DAMAGE  REPAIRS 21"); Sound("Miss", 0.36f);
	}
	private void Persist()
	{
		if (SaveProfile("GridCity", "district.json", new Save(_cells, _density, _cash, _month, _history))) { _saves++; Notice("DISTRICT SAVED"); }
		else Notice("SAVE FAILED");
	}
	private void Notice(string message) { _message = 2.2f; _notice.Text = message; }
	protected override object Snapshot() => new { Month = _month, Cash = _cash, Population = _population, Powered = _powered, Zoning = _built, Growth = _growth, Storms = _storms, Saves = _saves, Restored = _restored };
}
