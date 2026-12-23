using System.Numerics;

namespace Lion.Engine;

/// <summary>A finite walkable segment in world pixels, for controllers that resolve one-way landing.</summary>
public readonly struct OneWaySurface
{
	/// <summary>Creates a horizontal or sloped platform from left to right.</summary>
	public OneWaySurface(Vector2 left, Vector2 right)
	{
		if (!float.IsFinite(left.X) || !float.IsFinite(left.Y) || !float.IsFinite(right.X) || !float.IsFinite(right.Y)
			|| left.X >= right.X) throw new ArgumentException("A one-way surface requires finite endpoints ordered by x.");
		Left = left;
		Right = right;
	}

	/// <summary>Left endpoint.</summary>
	public Vector2 Left { get; }
	/// <summary>Right endpoint.</summary>
	public Vector2 Right { get; }

	/// <summary>Samples the segment height when x lies within its endpoints.</summary>
	public bool TryHeight(float x, out float height)
	{
		height = 0;
		if (Left.X >= Right.X || !float.IsFinite(x) || x < Left.X || x > Right.X) return false;
		height = HeightAt(x);
		return true;
	}

	/// <summary>Sweeps the controller's foot point, accepting only descending crossings from above the segment.</summary>
	/// <remarks>The fraction is measured along the complete requested movement. Query multiple surfaces and take the smallest fraction.</remarks>
	public bool TryLand(Vector2 previousFoot, Vector2 nextFoot, out Vector2 hit, out float fraction)
	{
		hit = default;
		fraction = 0;
		if (Left.X >= Right.X || !float.IsFinite(previousFoot.X) || !float.IsFinite(nextFoot.X)
			|| !float.IsFinite(previousFoot.Y) || !float.IsFinite(nextFoot.Y) || nextFoot.Y >= previousFoot.Y) return false;
		float from = previousFoot.Y - HeightAt(previousFoot.X);
		float to = nextFoot.Y - HeightAt(nextFoot.X);
		if (from < -0.0001f || to > 0 || from <= to) return false;
		fraction = Math.Clamp(from / (from - to), 0, 1);
		float x = float.Lerp(previousFoot.X, nextFoot.X, fraction);
		if (!TryHeight(x, out float y)) return false;
		hit = new(x, y);
		return true;
	}

	private float HeightAt(float x) => Left.Y + (Right.Y - Left.Y) * ((x - Left.X) / (Right.X - Left.X));
}
