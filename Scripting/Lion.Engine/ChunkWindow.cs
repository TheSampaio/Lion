namespace Lion.Engine;

/// <summary>An integer chunk position, independent of pixel or tile size.</summary>
public readonly record struct ChunkCoordinate(int X, int Y)
{
	/// <summary>Converts a signed cell address to a containing chunk.</summary>
	public static ChunkCoordinate FromCell(int x, int y, int size)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
		return new(FloorDivide(x, size), FloorDivide(y, size));
	}

	private static int FloorDivide(int value, int size)
		=> value / size - (value % size < 0 ? 1 : 0);
}

/// <summary>Keeps a square window of streamed data or scene objects around a chunk coordinate.</summary>
/// <remarks>Owns entries until they leave the window. Call on the owning thread. Release callbacks must
/// release their entry without throwing. Persist gameplay edits independently of this cache.</remarks>
public sealed class ChunkWindow<T>(Func<ChunkCoordinate, T> load, Action<T> release) where T : class
{
	private readonly Dictionary<ChunkCoordinate, T> _chunks = [];
	private bool _positioned;
	private int _radius;
	private ChunkCoordinate _center;

	/// <summary>Number of loaded chunks.</summary>
	public int Count => _chunks.Count;

	/// <summary>Enumerates the active set. Do not move the window during enumeration.</summary>
	public IEnumerable<KeyValuePair<ChunkCoordinate, T>> Active => _chunks;

	/// <summary>Returns a loaded chunk or null. This lookup does not load data.</summary>
	public T? Find(ChunkCoordinate coordinate) => _chunks.GetValueOrDefault(coordinate);

	/// <summary>Loads missing chunks and releases departing chunks. A repeated request does no work.</summary>
	/// <remarks>If a load fails, newly loaded entries are released and the previous window is preserved.</remarks>
	public bool Move(ChunkCoordinate center, int radius)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(radius);
		if (_positioned && center == _center && radius == _radius) return false;
		int minX = checked(center.X - radius), maxX = checked(center.X + radius);
		int minY = checked(center.Y - radius), maxY = checked(center.Y + radius);
		List<ChunkCoordinate> added = [];
		try
		{
			for (long y = minY; y <= maxY; y++)
			for (long x = minX; x <= maxX; x++)
			{
				var key = new ChunkCoordinate((int)x, (int)y);
				if (_chunks.ContainsKey(key)) continue;
				_chunks.Add(key, load(key) ?? throw new InvalidOperationException("A chunk factory returned no entry."));
				added.Add(key);
			}
		}
		catch
		{
			foreach (var key in added) Remove(key);
			throw;
		}
		foreach (var key in _chunks.Keys.Where(key => key.X < minX || key.X > maxX || key.Y < minY || key.Y > maxY).ToArray())
			Remove(key);
		_center = center;
		_radius = radius;
		_positioned = true;
		return true;
	}

	/// <summary>Releases all loaded entries. An emptied window can be used again.</summary>
	public void Clear()
	{
		foreach (var key in _chunks.Keys.ToArray()) Remove(key);
		_positioned = false;
	}

	private void Remove(ChunkCoordinate key)
	{
		if (_chunks.Remove(key, out T? value)) release(value);
	}
}
