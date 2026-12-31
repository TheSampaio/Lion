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
	readonly Catalog _catalog;
	bool _restoringBackup;

	public SaveStore(string directory, Catalog catalog)
	{
		Directory = directory;
		_catalog = catalog;
	}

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
		state = Migrate(state);
		if (state.Home is not { House.Length: > 0, Owned: not null, Placed: not null, Bowl: not null, Stock: not null, Durability: not null } ||
			state.Stats is null || state.Best is null || state.Log is null || state.Memorial is null ||
			!double.IsFinite(state.Time) || state.Time < 0 || !double.IsFinite(state.ClockOrigin) ||
			!float.IsFinite(state.Pace) || state.Pace <= 0)
			throw new InvalidDataException("The saved world is incomplete.");
		if (state.Pet is { } pet &&
			(pet is not { Look: not null, Needs.Length: Needs.Count, Traits: not null, Moodlets: not null,
				Queue: not null, Likes: not null, Dislikes: not null, Equipped: not null, WornBefore: not null } ||
			pet.Current is { } activity && activity.Refills?.Length != Needs.Count ||
			pet.Look.Coat is < 0 or >= Simulation.CoatCount || pet.Look.Eyes is < 0 or >= Simulation.EyeCount ||
			pet.Look.Pattern is < 0 or >= Simulation.PatternCount || pet.Look.Build is < 0 or >= Simulation.BuildCount ||
			!Enum.IsDefined(pet.Stage)))
			throw new InvalidDataException("The saved pet is incomplete.");
		return state;
	}

	// Version 1 is the first schema. A later version upgrades older states here, one step at a time.
	static GameState Migrate(GameState state) => state;

	public void Save(GameState state, DateTime nowUtc)
	{
		System.IO.Directory.CreateDirectory(Directory);
		state.SavedUtc = nowUtc;
		File.WriteAllText(TempPath, Serialize(state));
		if (File.Exists(SavePath))
			File.Replace(TempPath, SavePath, _restoringBackup ? CorruptPath : BackupPath, ignoreMetadataErrors: true);
		else
			File.Move(TempPath, SavePath);
		_restoringBackup = false;
	}

	public LoadResult Load()
	{
		_restoringBackup = false;
		if (!File.Exists(SavePath) && !File.Exists(BackupPath))
			return new LoadResult(null, LoadSource.New, "");
		if (TryRead(SavePath) is { } state) return new LoadResult(state, LoadSource.Save, "Welcome back.");
		if (TryRead(BackupPath) is { } backup)
		{
			_restoringBackup = true;
			return new LoadResult(backup, LoadSource.Backup, "The save was damaged, so the backup was loaded.");
		}
		if (!File.Exists(SavePath))
			return new LoadResult(null, LoadSource.New, "The backup could not be read. A new world begins.");
		File.Move(SavePath, CorruptPath, overwrite: true);
		return new LoadResult(null, LoadSource.New, "The save could not be read. It was kept as save.corrupt.");
	}

	GameState? TryRead(string path)
	{
		try
		{
			if (!File.Exists(path)) return null;
			var state = Deserialize(File.ReadAllText(path));
			return MatchesCatalog(state) ? state : null;
		}
		catch (Exception exception) when (exception is JsonException or InvalidDataException or NotSupportedException or IOException)
		{
			return null;
		}
	}

	bool MatchesCatalog(GameState state)
	{
		bool HasItem(string id) => id is not null && _catalog.FindItem(id) is not null;
		var home = state.Home;
		if (_catalog.FindHouse(home.House) is null || !_catalog.Weather.Any(weather => weather.Id == state.Weather) ||
			!home.Placed.All(HasItem) || !home.Bowl.All(HasItem) || !home.Stock.Keys.All(HasItem) ||
			state.Log.Any(entry => entry?.Text is null) ||
			state.Memorial.Any(entry => entry?.Species is null || _catalog.FindSpecies(entry.Species) is null))
			return false;
		return state.Pet is not { } pet ||
			(pet.Species is not null && _catalog.FindSpecies(pet.Species) is not null && pet.Name is not null &&
			pet.Traits.All(id => id is not null && _catalog.FindTrait(id) is not null) &&
			(pet.Illness is null || pet.Illness.Id is not null && _catalog.FindIllness(pet.Illness.Id) is not null) &&
			pet.Moodlets.All(moodlet => moodlet?.Name is not null) && pet.Queue.All(command => command is not null) &&
			pet.Equipped.Values.All(HasItem));
	}
}
