using System.Numerics;
using Lion.Engine;

namespace Hearthling;

internal enum Skin { Panel, Button, Accent, Inset }

/// <summary>Stretches the middle of a frame while keeping its rounded edges at a fixed thickness.</summary>
internal sealed class UiSurface(Entity entity, SpriteRenderer[] parts, Vector2[] sizes)
{
	public const string Texture = "Art/UiFrames.png";
	static readonly float[] Cuts = [0.5f, 18f, 54f, 71.5f];
	public Entity Entity { get; } = entity;

	public void SetStyle(Skin skin)
	{
		float offset = (int)skin * 72;
		for (int row = 0; row < 3; row++)
		for (int col = 0; col < 3; col++)
		{
			int index = row * 3 + col;
			var minimum = new Vector2((offset + Cuts[col]) / 288, Cuts[row] / 72);
			var maximum = new Vector2((offset + Cuts[col + 1]) / 288, Cuts[row + 1] / 72);
			parts[index].SetRegion(minimum, maximum, sizes[index]);
		}
	}

	public void Color(Vector3 tint)
	{
		foreach (var part in parts) part.SetColor(tint);
	}
}
