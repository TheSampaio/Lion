namespace Lion.Engine;

/// <summary>Transfers game-owned state to the next scene without retaining old scene objects.</summary>
/// <remarks>Keep an instance in the game's managed session and store only values or managed data.</remarks>
public sealed class SceneHandoff<T> where T : class
{
	private T? _pending;

	/// <summary>Requests a scene load and stores state for its Awake handler. Ignores another request in flight.</summary>
	public bool Transfer(Scene source, string destination, T state)
	{
		ArgumentNullException.ThrowIfNull(state);
		if (_pending is not null) return false;
		source.Load(destination);
		_pending = state;
		return true;
	}

	/// <summary>Consumes the transferred state once. Returns null on a normal scene start.</summary>
	public T? Receive()
	{
		T? state = _pending;
		_pending = null;
		return state;
	}

	/// <summary>Drops a pending transfer when resetting the game session.</summary>
	public void Clear() => _pending = null;
}
