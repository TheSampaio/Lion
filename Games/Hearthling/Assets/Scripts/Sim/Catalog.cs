using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hearthling.Sim;

public enum Need { Hunger, Thirst, Energy, Hygiene, Bladder, Fun, Social, Comfort }

public enum ItemCategory { Food, Snack, Drink, Medicine, Hygiene, Toy, Furniture, House, Clothing }

public enum FurnitureRole { None, Bed, Bowl, Water, Litter, Decor }

public enum ActivitySource { None, Bowl, Water, Bed, Floor, Toy, Litter, Groom, Snack, Item }

public static class Needs
{
	public const int Count = 8;
	public static readonly string[] Keys = ["hunger", "thirst", "energy", "hygiene", "bladder", "fun", "social", "comfort"];

	/// <summary>Expands a name-keyed JSON map into a per-need array, filling absent needs.</summary>
	public static float[] FromMap(Dictionary<string, float>? map, float fallback)
	{
		var values = new float[Count];
		for (int i = 0; i < Count; i++)
			values[i] = map is not null && map.TryGetValue(Keys[i], out float value) ? value : fallback;
		return values;
	}
}

public sealed class BalanceDef
{
	public int StartingCoins { get; set; }
	public Dictionary<string, float> NeedBase { get; set; } = [];
	public Dictionary<string, float> MoodWeights { get; set; } = [];
	public float SleepEnergyPerHour { get; set; }
	public float FloorRestQuality { get; set; }
	public float ComfortPerHour { get; set; }
	public float HealthRegenPerHour { get; set; }
	public float StarvingHealthPerHour { get; set; }
	public float DehydratedHealthPerHour { get; set; }
	public float ExhaustedHealthPerHour { get; set; }
	public float ObeseHealthPerHour { get; set; }
	public float IllnessBaseChance { get; set; }
	public float VaccineDays { get; set; }
	public int VetTreatmentCost { get; set; }
	public int VaccineCost { get; set; }
	public int EmergencyCost { get; set; }
	public float CollapseHours { get; set; }
	public float OfflineGraceHours { get; set; }
	public float MaxOfflineDays { get; set; }
	public float WeightPerEnergy { get; set; }
	public int DailyAllowance { get; set; }
	public int StreakDays { get; set; }
	public int StreakBonus { get; set; }
	public int WorkPay { get; set; }
	public float WorkHours { get; set; }
	public float WorkMinEnergy { get; set; }
	public float SellRatio { get; set; }
	public int NightStartHour { get; set; }
	public int NightEndHour { get; set; }
	public float MinigameMinEnergy { get; set; }
	public float MinigameEnergyCost { get; set; }
	public float MinigameFun { get; set; }
	public float MinigameSocial { get; set; }

	[JsonIgnore] public float[] Base { get; set; } = new float[Needs.Count];
	[JsonIgnore] public float[] Weights { get; set; } = new float[Needs.Count];
}

public sealed class SpeciesDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public float LifespanDays { get; set; }
	public float IdealWeightKg { get; set; }
	public float DiseaseRisk { get; set; } = 1;
	public Dictionary<string, float> Needs { get; set; } = [];
	public string[] Favourites { get; set; } = [];
	public string Ears { get; set; } = "round";
	public string Tail { get; set; } = "puff";
	public float ColdComfortScale { get; set; } = 1;
	[JsonIgnore] public float[] NeedScale { get; set; } = [];
}

public sealed class TraitDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public string? Opposes { get; set; }
	public Dictionary<string, float> Needs { get; set; } = [];
	public Dictionary<string, float> Prefer { get; set; } = [];
	public Dictionary<string, float> Refuse { get; set; } = [];
	public float FunGain { get; set; } = 1;
	public float WeightBurn { get; set; } = 1;
	public float WeightGain { get; set; } = 1;
	public float LikedMoodScale { get; set; } = 1;
	public float MoodletScale { get; set; } = 1;
	public float DiseaseRisk { get; set; } = 1;
	[JsonIgnore] public float[] NeedScale { get; set; } = [];
}

public sealed class StageDef
{
	public LifeStage Id { get; set; }
	public Dictionary<string, float> Needs { get; set; } = [];
	public float DiseaseRisk { get; set; } = 1;
	public float MoodletScale { get; set; } = 1;
	public float Scale { get; set; } = 1;
	[JsonIgnore] public float[] NeedScale { get; set; } = [];
}

public sealed class IllnessDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public float BaseWeight { get; set; }
	public string[] Causes { get; set; } = [];
	public float GrowthPerHour { get; set; }
	public float RecoveryPerHour { get; set; }
	public string? Recovery { get; set; }
	public Dictionary<string, float> Needs { get; set; } = [];
	public float Comfort { get; set; }
	public float MoodPenalty { get; set; }
	public string Cure { get; set; } = "";
	public string? EscalatesTo { get; set; }
	public bool BlocksPlay { get; set; }
	[JsonIgnore] public float[] NeedScale { get; set; } = [];
}

public sealed class WeatherDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public float Weight { get; set; }
	public float Comfort { get; set; }
	public Dictionary<string, float> Needs { get; set; } = [];
	public string? Tag { get; set; }
	public string? Cause { get; set; }
	[JsonIgnore] public float[] NeedScale { get; set; } = [];
}

public sealed class HouseDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public int Price { get; set; }
	public int Slots { get; set; }
	public float Comfort { get; set; }
	public bool Starter { get; set; }
}

public sealed class ItemDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public ItemCategory Category { get; set; }
	public int Price { get; set; }
	public bool Starter { get; set; }
	public int Uses { get; set; } = 1;
	public int StarterUnits { get; set; }
	public float Hunger { get; set; }
	public float Thirst { get; set; }
	public float Energy { get; set; }
	public float Fun { get; set; }
	public float Social { get; set; }
	public float Comfort { get; set; }
	public float Weight { get; set; }
	public FurnitureRole Role { get; set; }
	public int Capacity { get; set; }
	public float RestQuality { get; set; } = 1;
	public int Durability { get; set; }
	public string? Slot { get; set; }
	public string? Tag { get; set; }
	public string? Cures { get; set; }

	/// <summary>Owned once and kept, rather than counted and used up.</summary>
	[JsonIgnore] public bool Unique => Category is ItemCategory.Furniture or ItemCategory.Clothing or ItemCategory.Toy;
	[JsonIgnore] public bool UsesSlot => Category == ItemCategory.Furniture && Role is not (FurnitureRole.Water or FurnitureRole.Litter);
}

public sealed class ActivityDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public string Tag { get; set; } = "";
	public ActivitySource Source { get; set; }
	public float Seconds { get; set; }
	public bool Sleep { get; set; }
	public bool Autonomous { get; set; }
	public Dictionary<string, float> Refills { get; set; } = [];
	/// <summary>What autonomy expects from the activity, when that differs from what it delivers.</summary>
	public Dictionary<string, float>? Advertise { get; set; }
	[JsonIgnore] public float[] RefillArray { get; set; } = [];
	[JsonIgnore] public float[] AdvertiseArray { get; set; } = [];
}

/// <summary>Every piece of content and balance, loaded from Assets/Data.</summary>
public sealed class Catalog
{
	public BalanceDef Balance { get; private set; } = new();
	public List<SpeciesDef> Species { get; private set; } = [];
	public List<TraitDef> Traits { get; private set; } = [];
	public List<StageDef> Stages { get; private set; } = [];
	public List<IllnessDef> Illnesses { get; private set; } = [];
	public List<WeatherDef> Weather { get; private set; } = [];
	public List<HouseDef> Houses { get; private set; } = [];
	public List<ItemDef> Items { get; private set; } = [];
	public List<ActivityDef> Activities { get; private set; } = [];

	readonly Dictionary<string, SpeciesDef> _species = [];
	readonly Dictionary<string, TraitDef> _traits = [];
	readonly Dictionary<string, IllnessDef> _illnesses = [];
	readonly Dictionary<string, WeatherDef> _weather = [];
	readonly Dictionary<string, HouseDef> _houses = [];
	readonly Dictionary<string, ItemDef> _items = [];
	readonly Dictionary<string, ActivityDef> _activities = [];

	public static readonly JsonSerializerOptions Json = new()
	{
		PropertyNameCaseInsensitive = true,
		ReadCommentHandling = JsonCommentHandling.Skip,
		AllowTrailingCommas = true,
		Converters = { new JsonStringEnumConverter() },
	};

	/// <param name="read">Returns the text of a resource path such as "Data/Items.json".</param>
	public static Catalog Load(Func<string, string> read)
	{
		T Parse<T>(string file) => JsonSerializer.Deserialize<T>(read("Data/" + file), Json)
			?? throw new InvalidDataException($"{file} is empty.");

		var catalog = new Catalog
		{
			Balance = Parse<BalanceDef>("Balance.json"),
			Species = Parse<List<SpeciesDef>>("Species.json"),
			Traits = Parse<List<TraitDef>>("Traits.json"),
			Stages = Parse<List<StageDef>>("Stages.json"),
			Illnesses = Parse<List<IllnessDef>>("Illnesses.json"),
			Weather = Parse<List<WeatherDef>>("Weather.json"),
			Houses = Parse<List<HouseDef>>("Houses.json"),
			Items = Parse<List<ItemDef>>("Items.json"),
			Activities = Parse<List<ActivityDef>>("Activities.json"),
		};
		catalog.Index();
		return catalog;
	}

	void Index()
	{
		Balance.Base = Needs.FromMap(Balance.NeedBase, 0);
		Balance.Weights = Needs.FromMap(Balance.MoodWeights, 1);
		foreach (var s in Species) { s.NeedScale = Needs.FromMap(s.Needs, 1); _species[s.Id] = s; }
		foreach (var t in Traits) { t.NeedScale = Needs.FromMap(t.Needs, 1); _traits[t.Id] = t; }
		foreach (var s in Stages) s.NeedScale = Needs.FromMap(s.Needs, 1);
		foreach (var i in Illnesses) { i.NeedScale = Needs.FromMap(i.Needs, 1); _illnesses[i.Id] = i; }
		foreach (var w in Weather) { w.NeedScale = Needs.FromMap(w.Needs, 1); _weather[w.Id] = w; }
		foreach (var h in Houses) _houses[h.Id] = h;
		foreach (var i in Items) _items[i.Id] = i;
		foreach (var a in Activities)
		{
			a.RefillArray = Needs.FromMap(a.Refills, 0);
			a.AdvertiseArray = a.Advertise is null ? a.RefillArray : Needs.FromMap(a.Advertise, 0);
			_activities[a.Id] = a;
		}
	}

	public SpeciesDef? FindSpecies(string id) => _species.GetValueOrDefault(id);
	public TraitDef? FindTrait(string id) => _traits.GetValueOrDefault(id);
	public IllnessDef? FindIllness(string id) => _illnesses.GetValueOrDefault(id);
	public HouseDef? FindHouse(string id) => _houses.GetValueOrDefault(id);
	public ItemDef? FindItem(string id) => _items.GetValueOrDefault(id);

	public SpeciesDef SpeciesOf(string id) => _species[id];
	public TraitDef Trait(string id) => _traits[id];
	public IllnessDef Illness(string id) => _illnesses[id];
	public WeatherDef WeatherOf(string id) => _weather[id];
	public HouseDef House(string id) => _houses[id];
	public ItemDef Item(string id) => _items[id];
	public ActivityDef Activity(string id) => _activities[id];
	public StageDef Stage(LifeStage stage) => Stages.First(s => s.Id == stage);

	/// <summary>Names every broken cross-reference, so bad data fails tests instead of play.</summary>
	public List<string> Validate()
	{
		var errors = new List<string>();
		if (Species.Count == 0) errors.Add("No species.");
		foreach (var s in Species)
			foreach (string food in s.Favourites)
				if (FindItem(food) is not { Category: ItemCategory.Food or ItemCategory.Snack })
					errors.Add($"Species {s.Id} favours unknown food {food}.");
		foreach (var t in Traits)
			if (t.Opposes is not null && FindTrait(t.Opposes) is null)
				errors.Add($"Trait {t.Id} opposes unknown trait {t.Opposes}.");
		foreach (var i in Illnesses)
		{
			if (FindItem(i.Cure) is not { Cures: var cures } || cures != i.Id)
				errors.Add($"Illness {i.Id} has no matching cure item {i.Cure}.");
			if (i.EscalatesTo is not null && FindIllness(i.EscalatesTo) is null)
				errors.Add($"Illness {i.Id} escalates to unknown {i.EscalatesTo}.");
		}
		foreach (LifeStage stage in Enum.GetValues<LifeStage>())
			if (Stages.All(s => s.Id != stage))
				errors.Add($"Stage {stage} has no data.");
		foreach (FurnitureRole role in new[] { FurnitureRole.Bed, FurnitureRole.Bowl, FurnitureRole.Water, FurnitureRole.Litter })
			if (!Items.Any(i => i.Starter && i.Role == role))
				errors.Add($"No starter furniture for role {role}.");
		if (!Houses.Any(h => h.Starter)) errors.Add("No starter house.");
		foreach (var i in Items.Where(i => i.Category == ItemCategory.Clothing))
			if (i.Slot is not ("Head" or "Face" or "Neck" or "Body"))
				errors.Add($"Clothing {i.Id} has an unknown slot {i.Slot}.");
		foreach (string id in new[] { "eat", "drink", "sleep", "nap_floor", "play_toy", "relief", "groom", "wander", "idle", "seek_attention",
			"raid_snacks", "feed", "give_drink", "pet", "play_together", "bathe", "work" })
			if (!_activities.ContainsKey(id))
				errors.Add($"Activity {id} is missing.");
		if (Weather.Sum(w => w.Weight) <= 0) errors.Add("Weather weights sum to zero.");
		return errors;
	}
}
