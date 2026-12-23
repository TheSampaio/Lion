using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class HoleRunner : TierThreeGame
{
	private const int Width = 23, Height = 13, Air = 0, Brick = 1, Ladder = 2, Rope = 3, Gold = 4, Wall = 5;
	private const int StartCell = 10 * Width + 3, ExitCell = 1 * Width + 20;
	private readonly int[] _cells = new int[Width * Height];
	private readonly float[] _refill = new float[Width * Height];
	private readonly SpriteRenderer[] _tiles = new SpriteRenderer[Width * Height], _ore = new SpriteRenderer[Width * Height];
	private readonly Entity[] _guards = new Entity[3];
	private readonly int[] _guardCells = new int[3];
	private readonly bool[] _walkable = new bool[Width * Height];
	private readonly GridPathfinder _routes = new(Width, Height);
	private Entity _player, _gate, _cursor;
	private int _runner, _stage, _left, _taken, _digs, _filled, _lives, _brush = Brick, _saved;
	private float _beat, _guardBeat, _grace;
	private bool _workshopPreview;
	private readonly bool[] _gold = new bool[Width * Height];

	protected override string Title => "Hole Runner";
	protected override string Subtitle => "SUNWELL SALVAGE";
	protected override string Brief => "CUT SOFT BRICKS / COLLECT INGOTS / REACH THE LIFT";
	protected override string Controls => Mode == 2 ? "WASD CURSOR   1-5 BRUSH   SPACE PAINT   F SAVE   TAB TEST" : "WASD CLIMB   Q / E DIG DIAGONALLY";
	protected override string[] Modes => ["SALVAGE / 5 LIVES", "COLLAPSE / 3 LIVES", "WORKSHOP"];
	protected override Vector3 Accent => new(1, 0.78f, 0.40f);
	protected override Vector3 Secondary => new(0.44f, 0.92f, 0.80f);
	private static Vector2 Point(int cell) => new((cell % Width - 11) * 45, (6 - cell / Width) * 39);

	protected override void Build()
	{
		for (int i = 0; i < _tiles.Length; i++)
		{
			_tiles[i] = Piece("Mine tile", 2, Point(i), new(44, 38), Dim, 4);
			_ore[i] = Piece("Sun ingot", 0, Point(i), new(19), Accent, 9);
		}
		_player = Piece("Salvager", 1, Point(StartCell), new(37), Paper, 14).Entity;
		for (int i = 0; i < _guards.Length; i++)
			_guards[i] = Piece("Toll warden", 3, Vector2.Zero, new(33), new(1, 0.47f, 0.43f), 13).Entity;
		_gate = Rect("Lift beacon", Point(ExitCell).X, Point(ExitCell).Y, 31, 32, Secondary * 0.32f, 3).Entity;
		_cursor = Rect("Workshop cursor", 0, 0, 40, 35, Secondary * 0.45f, 8).Entity;
		_lives = Mode == 1 ? 3 : 5;
		LoadStage();
	}

	private void LoadStage()
	{
		_stage++;
		Array.Clear(_refill);
		for (int i = 0; i < _cells.Length; i++)
		{
			int x = i % Width, y = i / Width;
			_cells[i] = x == 0 || x == Width - 1 || y == Height - 1 ? Wall
				: (x == 3 || x == 11 || x == 20) && y >= 1 && y <= 11 ? Ladder
				: (y == 3 || y == 7 || y == 11) && (x + y * _stage) % 9 != 3 ? Brick
				: (y == 4 || y == 8) && x > 6 && x < 17 ? Rope : Air;
		}
		_cells[11 * Width + 4] = Brick;
		_cells[11 * Width + 6] = Brick;
		foreach (int cell in new[] {10 * Width + 5, 10 * Width + 8, 6 * Width + 13, 6 * Width + 18, 2 * Width + 15, 2 * Width + 19})
		{
			_cells[cell] = Gold;
			if (_cells[cell + Width] == Air) _cells[cell + Width] = Brick;
		}
		if (Mode == 2 && LoadProfile<int[]>("HoleRunner", "workshop.json") is { Length: Width * Height } saved
			&& saved.All(tile => tile is >= Air and <= Wall))
			saved.CopyTo(_cells, 0);
		ResetActors();
	}

	private void ResetActors()
	{
		_runner = StartCell;
		_guardCells[0] = 10 * Width + 17;
		_guardCells[1] = 6 * Width + 12;
		_guardCells[2] = 2 * Width + 8;
		_grace = 1.5f;
		_left = 0;
		for (int i = 0; i < _cells.Length; i++)
		{
			_gold[i] = _cells[i] == Gold;
			if (_gold[i]) _left++;
			DrawTile(i);
		}
		DrawActors();
	}

	private void DrawTile(int i)
	{
		int tile = _cells[i];
		var art = _tiles[i];
		var position = Point(i);
		bool gap = _refill[i] > 0;
		art.Entity.SetVisible(tile is Brick or Wall or Ladder or Rope);
		art.Texture = TextureAsset.FromPath(tile == Ladder ? "Art/Ladder.png" : "Art/Piece2.png");
		art.SetRegion(Vector2.Zero, Vector2.One, tile switch { Ladder => new(16, 38), Rope => new(45, 5), _ => new(44, 38) });
		art.Entity.Transform.Position = position + new Vector2(0, tile == Rope ? 14 : 0);
		art.SetColor(tile switch
		{
			Ladder => Secondary * 0.68f, Rope => Secondary * 0.52f, Wall => Secondary * 0.33f,
			_ => Accent * (gap ? 0.19f : 0.64f)
		});
		_ore[i].Entity.SetVisible(_gold[i]);
	}

	private void DrawActors()
	{
		bool editing = Mode == 2 && !_workshopPreview;
		_player.SetVisible(!editing);
		_player.Transform.Position = Point(_runner);
		_cursor.SetVisible(editing);
		_cursor.Transform.Position = Point(_runner);
		for (int i = 0; i < _guards.Length; i++)
		{
			_guards[i].SetVisible(!editing);
			_guards[i].Transform.Position = Point(_guardCells[i]);
		}
		_gate.SetVisible(_left == 0 || editing);
		Status(0, editing ? "SALVAGE WORKSHOP" : $"MINE {_stage} / 3   LIVES {_lives}");
		Status(1, editing ? $"{_brush + 1} {BrushName(_brush)}   F SAVE" : $"INGOTS {_left:00}");
		Status(2, editing ? "TAB TEST" : _left == 0 ? "LIFT OPEN" : "LIFT SEALED");
	}

	private static string BrushName(int brush) => brush switch { Brick => "BRICK", Ladder => "LADDER", Rope => "ROPE", Gold => "INGOT", _ => "AIR" };

	protected override void Simulate()
	{
		if (Mode == 2 && Edge(258))
		{
			_workshopPreview = !_workshopPreview;
			ResetActors();
			Prompt(_workshopPreview ? "WASD CLIMB   Q / E DIG   TAB EDIT" : Controls);
		}
		_beat -= Step;
		if (Mode == 2 && !_workshopPreview) { Edit(); return; }
		_grace -= Step;
		for (int i = 0; i < _refill.Length; i++)
		{
			if (_refill[i] <= 0 || (_refill[i] -= Step) > 0) continue;
			_filled++;
			DrawTile(i);
			for (int j = 0; j < _guards.Length; j++) if (_guardCells[j] == i) _guardCells[j] = 10 * Width + 15 + j;
			if (_runner == i) LoseLife();
		}
		if (Edge(81)) Dig(-1);
		if (Edge(69)) Dig(1);
		if (_beat <= 0)
		{
			_beat = 0.115f;
			_runner = Follow(_runner, Drive());
			if (_gold[_runner]) { _gold[_runner] = false; _left--; _taken++; DrawTile(_runner); Sound("Tap"); }
			if (_runner == ExitCell && _left == 0)
			{
				if (Mode == 2 || _stage == 3) Finish("SALVAGE COMPLETE");
				else { Sound("Clear"); LoadStage(); }
			}
		}
		if ((_guardBeat -= Step) <= 0)
		{
			_guardBeat = Mode == 1 ? 0.17f : 0.31f;
			for (int i = 0; i < _walkable.Length; i++) _walkable[i] = !Solid(i);
			for (int j = 0; j < _guards.Length; j++)
			{
				int guard = _guardCells[j];
				if (_refill[guard] > 0) continue;
				int route = _routes.NextStep(_walkable, guard, _runner);
				if (route < 0 || route == guard) continue;
				int change = route - guard;
				_guardCells[j] = Follow(guard, Math.Abs(change) == Width ? new(0, -Math.Sign(change)) : new(change, 0));
			}
		}
		if (_grace <= 0 && Array.IndexOf(_guardCells, _runner) >= 0) LoseLife();
		DrawActors();
	}

	private bool Solid(int cell) => (uint)cell >= _cells.Length || _cells[cell] == Wall || _cells[cell] == Brick && _refill[cell] <= 0;
	private int Follow(int cell, Vector2 drive)
	{
		if (_cells[cell] != Ladder && _cells[cell] != Rope && !Solid(cell + Width) && _cells[cell + Width] != Ladder)
			return cell + Width;
		int delta = 0;
		if (drive.Y > 0 && _cells[cell] == Ladder && cell >= Width) delta = -Width;
		else if (drive.Y < 0 && cell + Width < _cells.Length && (_cells[cell] == Ladder || _cells[cell + Width] == Ladder)) delta = Width;
		else if (drive.X != 0) delta = Math.Sign(drive.X);
		return !Solid(cell + delta) ? cell + delta : cell;
	}
	private void Dig(int dx)
	{
		int cell = _runner + Width + dx;
		if ((uint)cell >= _cells.Length || _cells[cell] != Brick || _refill[cell] > 0) return;
		_refill[cell] = Mode == 1 ? 3.2f : 5.2f;
		_digs++;
		DrawTile(cell);
		Sound("Break");
	}
	private void LoseLife()
	{
		_lives--;
		_runner = StartCell;
		_grace = 1.5f;
		Sound("Miss");
		if (_lives <= 0) Finish("SALVAGE LOST");
	}
	private void Edit()
	{
		var direction = Drive();
		if (_beat <= 0 && direction != Vector2.Zero)
		{
			int x = Math.Clamp(_runner % Width + Math.Sign(direction.X), 1, Width - 2);
			int y = Math.Clamp(_runner / Width - Math.Sign(direction.Y), 1, Height - 2);
			_runner = y * Width + x;
			_beat = 0.12f;
		}
		for (int i = 0; i < 5; i++) if (Key(49 + i)) _brush = i;
		if (Edge(32) && _runner != StartCell && _runner != ExitCell)
		{
			_cells[_runner] = _brush;
			_gold[_runner] = _brush == Gold;
			DrawTile(_runner);
			Sound("Tap");
		}
		bool save = Edge(70);
		DrawActors();
		if (save)
		{
			if (SaveProfile("HoleRunner", "workshop.json", _cells)) { _saved++; Prompt("LEVEL SAVED   TAB TEST"); }
			else Prompt("SAVE FAILED   F RETRY");
		}
	}
	protected override object Snapshot() => new { Mine = _stage, Digs = _digs, Refilled = _filled, Gold = _taken, Cell = _runner, Saved = _saved, Preview = _workshopPreview };
}
