using System.Numerics;

namespace Lion.Engine;

/// <summary>One contiguous, uniformly timed strip of frames in a rectangular sprite atlas.</summary>
public sealed class SpriteAnimationClip
{
	private readonly int _columns, _rows, _first;
	private readonly float _secondsPerFrame;
	/// <summary>Number of frames in this clip.</summary>
	public int FrameCount { get; }
	/// <summary>Whether playback wraps to the start.</summary>
	public bool Loop { get; }
	/// <summary>Size of each rendered frame in world pixels.</summary>
	public Vector2 Size { get; }

	/// <summary>Creates a clip. Frame indices begin at the lower-left corner and advance across each row.</summary>
	public SpriteAnimationClip(int columns, int rows, int first, int count, float secondsPerFrame, Vector2 size, bool loop = true)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
		ArgumentOutOfRangeException.ThrowIfNegative(first);
		if (count <= 0 || (long)first + count > (long)columns * rows || first > int.MaxValue - count)
			throw new ArgumentOutOfRangeException(nameof(count));
		if (!float.IsFinite(secondsPerFrame) || secondsPerFrame <= 0) throw new ArgumentOutOfRangeException(nameof(secondsPerFrame));
		if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 0 || size.Y <= 0)
			throw new ArgumentOutOfRangeException(nameof(size));
		_columns = columns;
		_rows = rows;
		_first = first;
		_secondsPerFrame = secondsPerFrame;
		FrameCount = count;
		Size = size;
		Loop = loop;
	}

	/// <summary>Returns the local frame at an elapsed time in seconds.</summary>
	public int FrameAt(double elapsed)
	{
		if (!double.IsFinite(elapsed) || elapsed < 0) throw new ArgumentOutOfRangeException(nameof(elapsed));
		double duration = (double)_secondsPerFrame * FrameCount;
		if (!Loop && elapsed >= duration) return FrameCount - 1;
		return Math.Min(FrameCount - 1, (int)((elapsed % duration) / _secondsPerFrame));
	}

	/// <summary>Returns bottom-up normalized texture bounds for a local frame.</summary>
	public (Vector2 Minimum, Vector2 Maximum) Region(int frame)
	{
		if ((uint)frame >= (uint)FrameCount) throw new ArgumentOutOfRangeException(nameof(frame));
		int index = _first + frame;
		int x = index % _columns, y = index / _columns;
		return (new(x / (float)_columns, y / (float)_rows), new((x + 1f) / _columns, (y + 1f) / _rows));
	}
}

/// <summary>Applies animation clips to a native sprite. Assign its atlas texture before playback.</summary>
public sealed class SpriteAnimator(SpriteRenderer sprite)
{
	private SpriteAnimationClip? _clip;
	private double _elapsed;
	/// <summary>Local frame currently displayed, or -1 before selecting a clip.</summary>
	public int Frame { get; private set; } = -1;

	/// <summary>Starts a different clip or explicitly restarts the current one.</summary>
	public void Play(SpriteAnimationClip clip, bool restart = false)
	{
		ArgumentNullException.ThrowIfNull(clip);
		if (ReferenceEquals(_clip, clip) && !restart) return;
		_clip = clip;
		_elapsed = 0;
		Frame = -1;
		Update(0);
	}

	/// <summary>Advances playback using simulation seconds. Only changed frames update the renderer.</summary>
	public void Update(float seconds)
	{
		if (!float.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
		if (_clip is null) return;
		_elapsed += seconds;
		int frame = _clip.FrameAt(_elapsed);
		if (frame == Frame) return;
		var (minimum, maximum) = _clip.Region(frame);
		sprite.SetRegion(minimum, maximum, _clip.Size);
		Frame = frame;
	}
}
