namespace Lion.Engine;

/// <summary>Builds one shortest-path direction field to a goal for many agents sharing a grid.</summary>
public sealed class GridFlowField
{
	private readonly int _width, _height;
	private readonly int[] _queue, _next;

	/// <summary>Allocates reusable search storage for a row-major four-neighbor grid.</summary>
	public GridFlowField(int width, int height)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
		_width = width;
		_height = height;
		_queue = new int[checked(width * height)];
		_next = new int[_queue.Length];
		Array.Fill(_next, -1);
	}

	/// <summary>Rebuilds the field using the supplied walkability. Returns false when the goal is blocked or invalid.</summary>
	public bool Build(ReadOnlySpan<bool> walkable, int goal)
	{
		if (walkable.Length != _next.Length) throw new ArgumentException("Expected one entry per cell.", nameof(walkable));
		Array.Fill(_next, -1);
		if ((uint)goal >= (uint)_next.Length || !walkable[goal]) return false;
		_next[goal] = goal;
		_queue[0] = goal;
		int tail = 1;
		for (int head = 0; head < tail; head++)
		{
			int cell = _queue[head], row = cell / _width, column = cell % _width;
			if (column > 0) Visit(walkable, cell - 1, cell, ref tail);
			if (column + 1 < _width) Visit(walkable, cell + 1, cell, ref tail);
			if (row > 0) Visit(walkable, cell - _width, cell, ref tail);
			if (row + 1 < _height) Visit(walkable, cell + _width, cell, ref tail);
		}
		return true;
	}

	/// <summary>Returns a step toward the goal, the cell itself at the goal, or -1 when unreachable.</summary>
	public int Next(int cell) => (uint)cell < (uint)_next.Length ? _next[cell] : -1;

	private void Visit(ReadOnlySpan<bool> walkable, int cell, int parent, ref int tail)
	{
		if (!walkable[cell] || _next[cell] >= 0) return;
		_next[cell] = parent;
		_queue[tail++] = cell;
	}
}
