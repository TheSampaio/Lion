namespace Lion.Engine;

/// <summary>Editable occupancy at one sample per pixel in bottom-up row order.</summary>
public sealed class PixelMask
{
	private readonly bool[] _solid;
	/// <summary>Number of pixels per row.</summary>
	public int Width { get; }
	/// <summary>Number of rows in the mask.</summary>
	public int Height { get; }

	/// <summary>Creates an empty mask with fixed dimensions.</summary>
	public PixelMask(int width, int height)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
		Width = width;
		Height = height;
		_solid = new bool[checked(width * height)];
	}

	/// <summary>Queries a pixel. Points outside the mask are empty.</summary>
	public bool IsSolid(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height && _solid[y * Width + x];

	/// <summary>Reads a complete row for collision extraction or rendering.</summary>
	public ReadOnlySpan<bool> Row(int y)
	{
		if ((uint)y >= (uint)Height) throw new ArgumentOutOfRangeException(nameof(y));
		return _solid.AsSpan(y * Width, Width);
	}

	/// <summary>Clears all occupied samples without changing the mask dimensions.</summary>
	public void Clear() => Array.Clear(_solid);

	/// <summary>Sets a clipped rectangle, returning the number of samples that changed value.</summary>
	public int Fill(int x, int y, int width, int height, bool solid)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(width);
		ArgumentOutOfRangeException.ThrowIfNegative(height);
		int left = Math.Clamp(x, 0, Width), right = (int)Math.Clamp((long)x + width, 0, Width);
		int bottom = Math.Clamp(y, 0, Height), top = (int)Math.Clamp((long)y + height, 0, Height);
		int changed = 0;
		for (int row = bottom; row < top; row++)
			for (int i = row * Width + left; i < row * Width + right; i++)
			{
				if (_solid[i] == solid) continue;
				_solid[i] = solid;
				changed++;
			}
		return changed;
	}

	/// <summary>Fills or carves a clipped disk. Radius zero affects the center pixel.</summary>
	public int Disk(int x, int y, int radius, bool solid)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(radius);
		int changed = 0;
		int bottom = (int)Math.Clamp((long)y - radius, 0, Height);
		int top = (int)Math.Clamp((long)y + radius + 1, 0, Height);
		for (int row = bottom; row < top; row++)
		{
			long dy = (long)row - y;
			int half = (int)Math.Sqrt((long)radius * radius - dy * dy);
			int left = (int)Math.Clamp((long)x - half, 0, Width);
			int right = (int)Math.Clamp((long)x + half + 1, 0, Width);
			changed += Fill(left, row, right - left, 1, solid);
		}
		return changed;
	}
}
