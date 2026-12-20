using System.Globalization;
using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class Coil : ArcadeGame
{
	private const int Width = 24, Height = 14, InitialLength = 4, Goal = 18, Capacity = InitialLength + Goal;
	private const float CellSize = 35;
	private static readonly Cell[] Directions = [new(1, 0), new(0, 1), new(-1, 0), new(0, -1)];
	private static readonly Vector3 Charge = new(1, 0.72f, 0.29f);
	private readonly Cell[] _body = new Cell[Capacity];
	private readonly Entity[] _pieces = new Entity[Capacity];
	private readonly bool[] _occupied = new bool[Width * Height];
	private readonly bool[] _blocked = new bool[Width * Height];
	private readonly int[] _turns = new int[2], _records = new int[2];
	private Entity _food;
	private Cell _node;
	private int _head, _length, _direction, _buffered, _points, _nodes, _steps;
	private float _clock, _entryDelay, _pulse;
	private string _save = "";
	private string _failure = "";
	private readonly record struct Cell(int X, int Y)
	{
		internal int Index => Y * Width + X;
		internal bool InBounds => (uint)X < Width && (uint)Y < Height;
		internal Vector2 Point => new((X - (Width - 1) * 0.5f) * CellSize, (Y - (Height - 1) * 0.5f) * CellSize);
		internal Cell Add(Cell other) => new(X + other.X, Y + other.Y);
	}
	protected override string Title => "Coil";
	protected override string Subtitle => "CONDUCTOR LAB";
	protected override string Brief => "HARVEST 18 NODES / KEEP CLEAR OF THE LIVE COIL";
	protected override string Controls => "WASD OR ARROWS TURN";
	protected override string[] Modes => ["PRACTICE", "REACTOR"];
	protected override Vector3 Accent => new(0.62f, 0.95f, 0.38f);
	protected override Vector3 Secondary => new(0.29f, 0.79f, 0.72f);
	private int Level => 1 + _nodes / 4;
	private float Interval => (Mode == 0 ? 0.27f : 0.215f) - (Level - 1) * 0.028f;

	protected override void Build()
	{
		string root = Environment.GetEnvironmentVariable("LION_ARCADE_SAVE_DIRECTORY") ??
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LionGames", "Coil");
		_save = Path.Combine(root, "Records.txt");
		ReadRecords();
		Rect("Copper rack", 0, 0, Width * CellSize + 8, Height * CellSize + 8, Secondary * 0.45f, -8);
		Rect("Grid substrate", 0, 0, Width * CellSize, Height * CellSize, new(0.034f, 0.075f, 0.09f), -7);
		for (int i = 1; i < Width; i++) Rect("Column line", (i - Width * 0.5f) * CellSize, 0, 1, Height * CellSize, Secondary * 0.20f, -6);
		for (int i = 1; i < Height; i++) Rect("Row line", 0, (i - Height * 0.5f) * CellSize, Width * CellSize, 1, Secondary * 0.20f, -6);
		if (Mode == 1)
		{
			for (int i = 0; i < 4; i++)
			{
				Block(6, 2 + i); Block(17, 8 + i);
				Block(10 + i, 3); Block(10 + i, 10);
			}
		}
		for (int i = 0; i < _pieces.Length; i++)
		{
			_pieces[i] = Sprite(i == 0 ? "Coil head" : "Coil segment", i == 0 ? "Art/Piece1.png" : "Art/Piece2.png",
				Vector2.Zero, new(i == 0 ? 32 : 28), 12, Accent * (i == 0 ? 1 : 0.60f + (i % 4) * 0.09f)).Entity;
			_pieces[i].SetVisible(i < InitialLength);
		}
		_food = Sprite("Charge node", "Art/Piece0.png", Vector2.Zero, new(23), 14, Charge).Entity;
		_head = Capacity - 1;
		_length = InitialLength;
		for (int offset = 0; offset < _length; offset++)
		{
			Cell cell = new(5 - offset, 7);
			_body[Index(offset)] = cell;
			_occupied[cell.Index] = true;
		}
		_entryDelay = 0.85f;
		PlaceNode();
		Redraw();
		Hud();
	}

	private int Index(int offset) => (_head + Capacity - offset) % Capacity;
	private void Block(int x, int y)
	{
		Cell cell = new(x, y);
		_blocked[cell.Index] = true;
		Sprite("Insulator", "Art/Piece3.png", cell.Point, new(32), 3, Secondary * 0.57f);
	}

	protected override void Tick(float dt)
	{
		QueueTurns();
		_pulse += dt * 8;
		_food.Transform.Scale = new(0.95f + 0.16f * MathF.Sin(_pulse));
		if (_entryDelay > 0) { _entryDelay -= dt; return; }
		_clock += dt;
		while (_clock >= Interval && Playing)
		{
			_clock -= Interval;
			Step();
		}
	}

	private void QueueTurns()
	{
		if (Press(1) || Press(5)) Queue(0);
		if (Press(2) || Press(6)) Queue(1);
		if (Press(0) || Press(4)) Queue(2);
		if (Press(3) || Press(7)) Queue(3);
	}
	private void Queue(int direction)
	{
		if (_buffered == _turns.Length) return;
		int previous = _buffered == 0 ? _direction : _turns[_buffered - 1];
		if (direction != previous && (direction + 2) % 4 != previous) _turns[_buffered++] = direction;
	}

	private void Step()
	{
		if (_buffered > 0)
		{
			_direction = _turns[0];
			_turns[0] = _turns[1];
			_buffered--;
		}
		Cell next = _body[_head].Add(Directions[_direction]);
		Cell tail = _body[Index(_length - 1)];
		bool grow = next == _node;
		if (!next.InBounds || _blocked[next.Index] || (_occupied[next.Index] && (grow || next != tail)))
		{
			_failure = !next.InBounds ? "Wall" : _blocked[next.Index] ? "Insulator" : "Body";
			Sound("Miss");
			Finish("COIL BURNOUT");
			return;
		}
		_steps++;
		if (!grow) _occupied[tail.Index] = false;
		_head = (_head + 1) % Capacity;
		_body[_head] = next;
		_occupied[next.Index] = true;
		if (grow)
		{
			_pieces[_length++].SetVisible(true);
			_nodes++;
			_points += 100 + 25 * (Level - 1);
			SaveRecord();
			Hud();
			Sound(_nodes % 4 == 0 ? "Start" : "Hit", 0.65f);
			if (_nodes == Goal)
			{
				_food.SetVisible(false);
				Redraw();
				Finish("CIRCUIT CLOSED");
				return;
			}
			PlaceNode();
		}
		Redraw();
	}

	private void PlaceNode()
	{
		int remaining = Width * Height - _length - (Mode == 1 ? 16 : 0);
		int choice = Random.Shared.Next(remaining);
		for (int i = 0; i < _occupied.Length; i++)
		{
			if (_occupied[i] || _blocked[i] || choice-- != 0) continue;
			_node = new(i % Width, i / Width);
			_food.Transform.Position = _node.Point;
			return;
		}
	}
	private void Redraw()
	{
		for (int i = 0; i < _length; i++) _pieces[i].Transform.Position = _body[Index(i)].Point;
		_pieces[0].Transform.Rotation = (_direction - 1) * 90;
	}
	private void Hud()
	{
		Status(0, $"SIGNAL  {Level}");
		Status(1, $"NODES  {_nodes:00} / {Goal}");
		Status(2, $"SCORE  {_points}   BEST  {_records[Mode]}");
	}
	private void ReadRecords()
	{
		try
		{
			string[] lines = File.ReadAllLines(_save);
			for (int i = 0; i < Math.Min(lines.Length, _records.Length); i++)
				if (int.TryParse(lines[i], NumberStyles.None, CultureInfo.InvariantCulture, out int value))
					_records[i] = Math.Max(_records[i], value);
		}
		catch (IOException) { }
		catch (UnauthorizedAccessException) { }
	}
	private void SaveRecord()
	{
		if (_points <= _records[Mode]) return;
		_records[Mode] = _points;
		string temporary = _save + "." + Environment.ProcessId + ".tmp";
		try
		{
			using var gate = new Mutex(false, @"Local\LionCoilRecords");
			try { if (!gate.WaitOne(50)) return; }
			catch (AbandonedMutexException) { }
			try
			{
				ReadRecords();
				Directory.CreateDirectory(Path.GetDirectoryName(_save)!);
				File.WriteAllLines(temporary, Array.ConvertAll(_records, score => score.ToString(CultureInfo.InvariantCulture)));
				File.Move(temporary, _save, true);
			}
			finally { gate.ReleaseMutex(); }
		}
		catch (IOException) { }
		catch (UnauthorizedAccessException) { }
	}
	protected override object Snapshot()
	{
		int[] cells = new int[_length];
		for (int i = 0; i < _length; i++) cells[i] = _body[Index(i)].Index;
		var p = _body[_head];
		return new { Head = p.Index, Direction = _direction, Cells = cells, Node = _node.Index, Nodes = _nodes,
			Level, Interval, Steps = _steps, Points = _points, Best = _records[Mode], Failure = _failure, Ready = _entryDelay <= 0 };
	}
}
