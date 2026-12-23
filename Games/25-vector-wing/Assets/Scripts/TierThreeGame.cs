using System.Numerics;
using System.Text.Json;
using Lion.Engine;

namespace LionArcade;

public abstract class TierThreeGame : TierTwoGame
{
	protected Entity AttachInterfaceToCamera()
	{
		var camera = World.FindComponent<Camera2D>()!.Entity;
		for (int i = 0; i < World.EntityCount; i++)
		{
			var entity = World.GetEntity(i);
			if (entity != Entity && entity != camera && !entity.Parent.IsValid) entity.SetParent(camera, false);
		}
		return camera;
	}

	protected static bool Near(Vector2 a, Vector2 b, float radius) => Vector2.DistanceSquared(a, b) < radius * radius;

	protected static T? LoadProfile<T>(string game, string file) where T : class
	{
		try { return JsonSerializer.Deserialize<T>(File.ReadAllText(ProfilePath(game, file))); }
		catch (IOException) { return null; }
		catch (UnauthorizedAccessException) { return null; }
		catch (JsonException) { return null; }
	}

	protected static bool SaveProfile<T>(string game, string file, T data)
	{
		string path = ProfilePath(game, file);
		string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(pending, JsonSerializer.Serialize(data));
			File.Move(pending, path, true);
			return true;
		}
		catch (IOException) { return false; }
		catch (UnauthorizedAccessException) { return false; }
		finally
		{
			try { if (File.Exists(pending)) File.Delete(pending); }
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
		}
	}

	private static string ProfilePath(string game, string file)
		=> Path.Combine(Environment.GetEnvironmentVariable("LION_ARCADE_PROFILE")
			?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LionArcade", game, file);

	protected readonly record struct Ledge(float Left, float Right, float Top)
	{
		public bool Land(Vector2 previous, Vector2 next, out Vector2 point)
			=> new OneWaySurface(new(Left, Top), new(Right, Top)).TryLand(previous, next, out point, out _);
	}
}
