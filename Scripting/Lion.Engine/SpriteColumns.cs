using System.Numerics;

namespace Lion.Engine;

/// <summary>Draws independently positioned, textured vertical spans using reusable sprites.</summary>
public sealed class SpriteColumns
{
	private readonly SpriteRenderer[] _columns;
	private readonly float _left, _width;
	/// <summary>Number of independently drawn columns.</summary>
	public int Count => _columns.Length;

	/// <summary>Places columns side by side between the given horizontal world coordinates.</summary>
	public SpriteColumns(Scene scene, TextureAsset texture, int count, float left, float right, int order = 0)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
		if (!float.IsFinite(left) || !float.IsFinite(right) || right <= left)
			throw new ArgumentOutOfRangeException(nameof(right));
		_left = left;
		_width = (right - left) / count;
		_columns = new SpriteRenderer[count];
		for (int i = 0; i < count; i++)
		{
			var entity = scene.CreateEntity("Sprite column");
			_columns[i] = entity.AddComponent<SpriteRenderer>(renderer =>
			{
				renderer.Texture = texture;
				renderer.Order = order;
			});
		}
	}

	/// <summary>Shows a span in world pixels. Equal bounds hide the span.</summary>
	public void Set(int index, float bottom, float top, Vector3 tint, float u0 = 0, float u1 = 1)
	{
		if (!float.IsFinite(bottom) || !float.IsFinite(top) || top < bottom)
			throw new ArgumentOutOfRangeException(nameof(top));
		var column = _columns[index];
		column.Entity.SetVisible(top > bottom);
		if (top == bottom) return;
		column.Entity.Transform.Position = new(_left + (index + 0.5f) * _width, (bottom + top) * 0.5f);
		column.SetRegion(new(u0, 0), new(u1, 1), new(_width + 0.015f, top - bottom));
		column.SetColor(tint);
	}
}
