using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public abstract class TierFiveGame : TierFourGame
{
	protected void ShadeHud(Entity camera)
	{
		Vector3 shade = new(0.045f, 0.065f, 0.087f);
		Rect("Status backing", 0, 307, 1280, 52, shade, 109).Entity.SetParent(camera, false);
		Rect("Control backing", 0, -321, 1280, 43, shade, 109).Entity.SetParent(camera, false);
	}

	protected TextRenderer CameraLabel(Entity camera, string name, string value, float x, float y, float size, Vector3 tint)
	{
		var label = Label(name, value, x, y, size, tint);
		label.Entity.SetParent(camera, false);
		return label;
	}

	protected static Vector2 MoveGrid(Vector2 center, ref Vector2 velocity, float step, Vector2 half, Func<Vector2, bool> blocked, out bool landed)
	{
		landed = false;
		Vector2 travel = velocity * step;
		int count = Math.Max(1, (int)MathF.Ceiling(Math.Max(MathF.Abs(travel.X), MathF.Abs(travel.Y)) / 4));
		Vector2 delta = travel / count;
		for (int i = 0; i < count; i++)
		{
			Vector2 horizontal = center + new Vector2(delta.X, 0);
			if (delta.X != 0 && Obstructed(horizontal, half, blocked)) { velocity.X = 0; delta.X = 0; }
			else center.X = horizontal.X;
			Vector2 vertical = center + new Vector2(0, delta.Y);
			if (delta.Y != 0 && Obstructed(vertical, half, blocked))
			{
				landed |= delta.Y < 0;
				velocity.Y = 0; delta.Y = 0;
			}
			else center.Y = vertical.Y;
		}
		return center;
	}

	private static bool Obstructed(Vector2 center, Vector2 half, Func<Vector2, bool> solid)
		=> solid(center + half) || solid(center - half)
			|| solid(center + new Vector2(half.X, -half.Y)) || solid(center + new Vector2(-half.X, half.Y))
			|| solid(center);
}
