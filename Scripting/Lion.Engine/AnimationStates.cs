namespace Lion.Engine;

/// <summary>Chooses sprite clips with minimum state times, independent of input and physics.</summary>
public sealed class AnimationStates<TState> where TState : struct, Enum
{
	/// <summary>A named animation and the minimum time before ordinary requests can replace it.</summary>
	public readonly record struct State(SpriteAnimationClip Clip, float MinimumSeconds = 0);

	private readonly Dictionary<TState, State> _states;
	/// <summary>The selected animation state.</summary>
	public TState Current { get; private set; }
	/// <summary>Elapsed simulation time in the selected state.</summary>
	public float Elapsed { get; private set; }
	/// <summary>The clip associated with the current state.</summary>
	public SpriteAnimationClip Clip => _states[Current].Clip;

	/// <summary>Registers all available states and selects the starting clip.</summary>
	public AnimationStates(TState initial, IReadOnlyDictionary<TState, State> states)
	{
		ArgumentNullException.ThrowIfNull(states);
		_states = new(states);
		if (!_states.ContainsKey(initial)) throw new ArgumentOutOfRangeException(nameof(initial));
		foreach (var state in _states.Values)
		{
			ArgumentNullException.ThrowIfNull(state.Clip);
			if (!float.IsFinite(state.MinimumSeconds) || state.MinimumSeconds < 0)
				throw new ArgumentOutOfRangeException(nameof(states));
		}
		Current = initial;
	}

	/// <summary>Advances state time. Use the same timestep as the sprite animator.</summary>
	public void Advance(float elapsed)
	{
		if (!float.IsFinite(elapsed) || elapsed < 0) throw new ArgumentOutOfRangeException(nameof(elapsed));
		Elapsed += elapsed;
	}

	/// <summary>Changes state when the current one's minimum time has elapsed. Force interrupts a lock.</summary>
	public bool Select(TState next, bool force = false)
	{
		if (!_states.ContainsKey(next)) throw new ArgumentOutOfRangeException(nameof(next));
		if (EqualityComparer<TState>.Default.Equals(next, Current) || !force && Elapsed < _states[Current].MinimumSeconds)
			return false;
		Current = next;
		Elapsed = 0;
		return true;
	}
}
