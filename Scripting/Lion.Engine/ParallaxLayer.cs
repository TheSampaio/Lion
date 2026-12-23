using System.Numerics;

namespace Lion.Engine;

/// <summary>Projects a background anchor relative to a moving world camera.</summary>
/// <param name="Anchor">Layer position when the camera is at its origin.</param>
/// <param name="Travel">Fraction of camera movement visible on each axis. Zero stays fixed on screen.</param>
public readonly record struct ParallaxLayer(Vector2 Anchor, Vector2 Travel)
{
	/// <summary>Returns the world position that produces the chosen screen-space travel.</summary>
	public Vector2 Position(Vector2 camera, Vector2 cameraOrigin = default)
		=> Anchor + (camera - cameraOrigin) * (Vector2.One - Travel);

	/// <summary>Wraps the horizontal offset within one repeat and returns the layer's world position.</summary>
	public Vector2 RepeatX(Vector2 camera, float width, Vector2 cameraOrigin = default)
	{
		if (!float.IsFinite(width) || width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
		Vector2 offset = (camera - cameraOrigin) * Travel;
		float wrapped = offset.X - MathF.Floor(offset.X / width) * width;
		return new(Anchor.X + camera.X - cameraOrigin.X - wrapped,
			Anchor.Y + camera.Y - cameraOrigin.Y - offset.Y);
	}
}
