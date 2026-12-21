using System.Numerics;

namespace Lion.Engine;

/// <summary>Partitions a bottom-up, row-major map of solid tiles into disjoint rectangular colliders.</summary>
public static class SolidTilemap
{
	/// <summary>A merged region in tile coordinates.</summary>
	public readonly record struct Region(int X, int Y, int Width, int Height)
	{
		/// <summary>Converts the region to a pixel center, given the map's bottom-left corner.</summary>
		public Vector2 Center(Vector2 origin, Vector2 tileSize)
			=> origin + new Vector2(X + Width * 0.5f, Y + Height * 0.5f) * tileSize;

		/// <summary>Converts the size of the region to pixels.</summary>
		public Vector2 Size(Vector2 tileSize) => new Vector2(Width, Height) * tileSize;
	}

	/// <summary>Builds rectangles in deterministic row-major order. Call when loading or editing, not every step.</summary>
	public static List<Region> Merge(ReadOnlySpan<bool> solid, int width, int height)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
		if ((long)width * height != solid.Length) throw new ArgumentException("Map size does not match the cells.", nameof(solid));
		bool[] remaining = solid.ToArray();
		List<Region> regions = [];
		for (int y = 0; y < height; y++)
		for (int x = 0; x < width; x++)
		{
			if (!remaining[y * width + x]) continue;
			int run = 1;
			while (x + run < width && remaining[y * width + x + run]) run++;
			int rows = 1;
			while (y + rows < height && remaining.AsSpan((y + rows) * width + x, run).IndexOf(false) < 0)
				rows++;
			for (int row = 0; row < rows; row++)
				remaining.AsSpan((y + row) * width + x, run).Clear();
			regions.Add(new(x, y, run, rows));
		}
		return regions;
	}

	/// <summary>Creates one native static box per merged region. The caller owns the returned scene entities.</summary>
	public static Entity[] CreateColliders(Scene scene, ReadOnlySpan<bool> solid, int width, int height,
		Vector2 origin, Vector2 tileSize, int layer = 0, uint mask = Scene.AllLayers)
	{
		if (!float.IsFinite(tileSize.X) || !float.IsFinite(tileSize.Y) || tileSize.X <= 0 || tileSize.Y <= 0)
			throw new ArgumentOutOfRangeException(nameof(tileSize));
		if ((uint)layer >= 32) throw new ArgumentOutOfRangeException(nameof(layer));
		var regions = Merge(solid, width, height);
		var entities = new Entity[regions.Count];
		for (int i = 0; i < regions.Count; i++)
		{
			Region region = regions[i];
			var entity = scene.CreateEntity("Tilemap collider");
			entity.Transform.Position = region.Center(origin, tileSize);
			entity.AddComponent<RigidBody2D>(body => body.Configure(BodyType.Static, true));
			entity.AddComponent<BoxCollider2D>(collider =>
			{
				collider.Configure(region.Size(tileSize), friction: 0);
				collider.Layer = layer;
				collider.CollidesWith = mask;
			});
			entities[i] = entity;
		}
		return entities;
	}
}
