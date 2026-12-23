namespace Lion.Engine;

/// <summary>Reusable four-neighbor breadth-first search over a row-major walkability grid.</summary>
/// <remarks>Reuse one instance per search context. Searches allocate no memory and observe current caller-owned walkability.</remarks>
public sealed class GridPathfinder
{
	private readonly int[] _queue, _first;
	private readonly uint[] _seen;
	private uint _stamp;

	/// <summary>Creates reusable scratch storage for the given grid dimensions.</summary>
	public GridPathfinder(int width, int height)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
		Width = width;
		Height = height;
		int cells = checked(width * height);
		_queue = new int[cells];
		_first = new int[cells];
		_seen = new uint[cells];
	}

	/// <summary>Number of columns.</summary>
	public int Width { get; }
	/// <summary>Number of rows.</summary>
	public int Height { get; }

	/// <summary>Returns the first step of a shortest path, or -1 for invalid, blocked or disconnected endpoints.</summary>
	/// <param name="walkable">One element per cell, true for accessible cells.</param>
	/// <param name="start">The starting cell index. Returns this index when the goal has already been reached.</param>
	/// <param name="goal">The target cell index.</param>
	public int NextStep(ReadOnlySpan<bool> walkable, int start, int goal)
	{
		if (walkable.Length != _seen.Length) throw new ArgumentException("Expected exactly one value per cell.", nameof(walkable));
		if ((uint)start >= (uint)walkable.Length || (uint)goal >= (uint)walkable.Length || !walkable[start] || !walkable[goal])
			return -1;
		if (start == goal) return start;
		if (++_stamp == 0) { Array.Clear(_seen); _stamp = 1; }
		_queue[0] = start;
		_seen[start] = _stamp;
		_first[start] = -1;
		int tail = 1;
		for (int head = 0; head < tail; head++)
		{
			int cell = _queue[head], x = cell % Width, next = _first[cell];
			if (x > 0) Visit(walkable, cell - 1, next, ref tail);
			if (x < Width - 1) Visit(walkable, cell + 1, next, ref tail);
			if (cell >= Width) Visit(walkable, cell - Width, next, ref tail);
			if (cell + Width < _seen.Length) Visit(walkable, cell + Width, next, ref tail);
			if (_seen[goal] == _stamp) return _first[goal];
		}
		return -1;
	}

	private void Visit(ReadOnlySpan<bool> walkable, int cell, int first, ref int tail)
	{
		if (_seen[cell] == _stamp || !walkable[cell]) return;
		_seen[cell] = _stamp;
		_first[cell] = first < 0 ? cell : first;
		_queue[tail++] = cell;
	}
}
