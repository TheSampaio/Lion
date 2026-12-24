using System.Text.Json;

namespace Hearthling.Sim;

public enum LoadSource { Save, Backup, New }

public sealed record LoadResult(GameState? State, LoadSource Source, string Message);

/// <summary>Versioned JSON saves written atomically with one backup (SAVE-01, SAVE-02, SAVE-05).</summary>
public sealed class SaveStore
{
	public string Directory { get; }
	public string SavePath => Path.Combine(Directory, "save.json");
	public string BackupPath => Path.Combine(Directory, "save.bak");
	public string CorruptPath => Path.Combine(Directory, "save.corrupt");
	string TempPath => Path.Combine(Directory, "save.tmp");

	static readonly JsonSerializerOptions Options = new(Catalog.Json) { WriteIndented = false };

	public SaveStore(string directory) => Directory = directory;

	public static string DefaultDirectory(string? overrideDirectory) =>
		!string.IsNullOrWhiteSpace(overrideDirectory)
			? overrideDirectory
			: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Hearthling");

	public static string Serialize(GameState state) => JsonSerializer.Serialize(state, Options);

	public static GameState Deserialize(string json)
	{
		var state = JsonSerializer.Deserialize<GameState>(json, Options) ?? throw new InvalidDataException("The save is empty.");
		if (state.SchemaVersion < 1 || state.SchemaVersion > GameState.CurrentSchema)
			throw new InvalidDataException($"Unsupported save version {state.SchemaVersion}.");
		return Migrate(state);
	}

	// Version 1 is the first schema. A later version upgrades older states here, one step at a time.
	static GameState Migrate(GameState state) => state;

	public void Save(GameState state, DateTime nowUtc)
	{
		System.IO.Directory.CreateDirectory(Directory);
		state.SavedUtc = nowUtc;
		File.WriteAllText(TempPath, Serialize(state));
		if (File.Exists(SavePath))
			File.Replace(TempPath, SavePath, BackupPath, ignoreMetadataErrors: true);
		else
			File.Move(TempPath, SavePath);
	}

	public LoadResult Load()
	{
		if (!File.Exists(SavePath) && !File.Exists(BackupPath))
			return new LoadResult(null, LoadSource.New, "No save found. A new world begins.");
		if (TryRead(SavePath) is { } state) return new LoadResult(state, LoadSource.Save, "Welcome back.");
		if (TryRead(BackupPath) is { } backup) return new LoadResult(backup, LoadSource.Backup, "The save was damaged, so the backup was loaded.");
		if (File.Exists(SavePath)) File.Move(SavePath, CorruptPath, overwrite: true);
		return new LoadResult(null, LoadSource.New, "The save could not be read. It was kept as save.corrupt.");
	}

	static GameState? TryRead(string path)
	{
		try
		{
			return File.Exists(path) ? Deserialize(File.ReadAllText(path)) : null;
		}
		catch (Exception exception) when (exception is JsonException or InvalidDataException or NotSupportedException or IOException)
		{
			return null;
		}
	}
}
