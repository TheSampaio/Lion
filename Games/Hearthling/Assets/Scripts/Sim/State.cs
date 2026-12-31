namespace Hearthling.Sim;

public enum LifeStage { Egg, Baby, Child, Teen, Adult, Elder }

public enum Form { None, Radiant, Plain, Scruffy }

public enum DeathCause { None, OldAge, Neglect }

public enum CommandKind { Feed, Drink, Pet, Play, Bathe }

public enum MoodBand { Miserable, Sad, Fine, Happy, Elated }

public enum WeightClass { Underweight, Healthy, Overweight, Obese }

/// <summary>A deterministic xorshift64* generator whose whole state is one saved number.</summary>
public sealed class Rng
{
	public ulong State { get; set; }

	public Rng() : this(0x9E3779B97F4A7C15UL) { }
	public Rng(ulong seed) => State = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;

	public ulong NextULong()
	{
		ulong x = State;
		x ^= x >> 12; x ^= x << 25; x ^= x >> 27;
		State = x;
		return x * 0x2545F4914F6CDD1DUL;
	}

	/// <summary>Uniform in [0, 1).</summary>
	public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));
	public float Range(float min, float max) => min + (float)NextDouble() * (max - min);
	public int Next(int exclusiveMax) => exclusiveMax <= 0 ? 0 : (int)(NextDouble() * exclusiveMax);
	public bool Chance(double probability) => NextDouble() < probability;

	public int Weighted(IReadOnlyList<double> weights)
	{
		double total = 0;
		foreach (double w in weights) total += Math.Max(0, w);
		if (total <= 0) return -1;
		double roll = NextDouble() * total;
		for (int i = 0; i < weights.Count; i++)
		{
			roll -= Math.Max(0, weights[i]);
			if (roll < 0) return i;
		}
		return weights.Count - 1;
	}
}

public sealed class Appearance
{
	public int Coat { get; set; }
	public int Pattern { get; set; }
	public int Eyes { get; set; }
	public int Build { get; set; } = 1;
}

public sealed class Moodlet
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public float Value { get; set; }
	public double Remaining { get; set; }
}

public sealed class Illness
{
	public string Id { get; set; } = "";
	public float Severity { get; set; }
	public bool Diagnosed { get; set; }
}

/// <summary>What the pet is doing now. Refills are totals delivered in proportion to progress.</summary>
public sealed class Activity
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public string Tag { get; set; } = "";
	public double Duration { get; set; }
	public double Elapsed { get; set; }
	public float[] Refills { get; set; } = new float[Needs.Count];
	public float Weight { get; set; }
	public string? ItemId { get; set; }
	public bool Sleep { get; set; }
	public float RestQuality { get; set; } = 1;
	public bool Commanded { get; set; }
	public bool NightSleep { get; set; }
}

public sealed class Command
{
	public CommandKind Kind { get; set; }
	public string? ItemId { get; set; }
}

public sealed class Pet
{
	public string Name { get; set; } = "";
	public string Species { get; set; } = "";
	public Appearance Look { get; set; } = new();
	public List<string> Traits { get; set; } = [];
	public float[] Needs { get; set; } = new float[Sim.Needs.Count];
	public float Health { get; set; } = 100;
	/// <summary>Weight as a fraction of the species' ideal weight.</summary>
	public float Weight { get; set; } = 1;
	public double BornAt { get; set; }
	public LifeStage Stage { get; set; }
	public Form Form { get; set; }
	public float Care { get; set; }
	public int CareSamples { get; set; }
	public float BaseLifespanDays { get; set; }
	public List<Moodlet> Moodlets { get; set; } = [];
	public Illness? Illness { get; set; }
	public double VaccineUntil { get; set; } = -1;
	public Activity? Current { get; set; }
	public List<Command> Queue { get; set; } = [];
	/// <summary>Pet seconds left before a neglect death; negative when the pet has not collapsed.</summary>
	public double CollapseRemaining { get; set; } = -1;
	public bool CollapseSeen { get; set; }
	public Dictionary<string, string> Equipped { get; set; } = [];
	public HashSet<string> WornBefore { get; set; } = [];
	public List<string> Likes { get; set; } = [];
	public List<string> Dislikes { get; set; } = [];
	public bool Dead { get; set; }
	public DeathCause Cause { get; set; }
	public long WorkedDay { get; set; } = -1;
	public int EmergenciesUsed { get; set; }

	public float this[Need need]
	{
		get => Needs[(int)need];
		set => Needs[(int)need] = Math.Clamp(value, 0, 100);
	}

	public bool Asleep => Current?.Sleep == true;
	public bool Away => Current?.Id == "work";
	public bool Collapsed => CollapseRemaining >= 0;
	public bool Has(string trait) => Traits.Contains(trait);
}

public sealed class Home
{
	public string House { get; set; } = "";
	public HashSet<string> Owned { get; set; } = [];
	/// <summary>Placed furniture in placement order, so moving house can return the newest first.</summary>
	public List<string> Placed { get; set; } = [];
	/// <summary>Food waiting in the bowl, eaten front first.</summary>
	public List<string> Bowl { get; set; } = [];
	public int Water { get; set; }
	public int Mess { get; set; }
	public Dictionary<string, int> Stock { get; set; } = [];
	public Dictionary<string, int> Durability { get; set; } = [];

	public int Count(string item) => Stock.GetValueOrDefault(item);
}

public sealed class MemorialEntry
{
	public string Name { get; set; } = "";
	public string Species { get; set; } = "";
	public Form Form { get; set; }
	public float AgeDays { get; set; }
	public DeathCause Cause { get; set; }
	public float Care { get; set; }
	public int Generation { get; set; }
}

public sealed class LogEntry
{
	public double Time { get; set; }
	public string Text { get; set; } = "";
}

public sealed class Counters
{
	public int Meals { get; set; }
	public int Drinks { get; set; }
	public int Accidents { get; set; }
	public int Illnesses { get; set; }
	public int ToysBroken { get; set; }
	public int Refusals { get; set; }
	public int HourTicks { get; set; }
	public int DayTicks { get; set; }

	public Counters Copy() => (Counters)MemberwiseClone();
}

public sealed class GameState
{
	public const int CurrentSchema = 1;

	[System.Text.Json.Serialization.JsonRequired]
	public int SchemaVersion { get; set; } = CurrentSchema;
	public ulong RngState { get; set; }
	/// <summary>Pet seconds since the world began, across generations.</summary>
	public double Time { get; set; }
	/// <summary>Seconds after local midnight at which the world began.</summary>
	public double ClockOrigin { get; set; }
	public string Weather { get; set; } = "mild";
	public int Generation { get; set; } = 1;
	public int Coins { get; set; }
	public string? LastDaily { get; set; }
	public int Streak { get; set; }
	public float Pace { get; set; } = 1;
	public Dictionary<string, int> Best { get; set; } = [];
	public List<LogEntry> Log { get; set; } = [];
	public Counters Stats { get; set; } = new();
	public List<MemorialEntry> Memorial { get; set; } = [];
	public Pet? Pet { get; set; }
	public Home Home { get; set; } = new();
	[System.Text.Json.Serialization.JsonRequired]
	public DateTime SavedUtc { get; set; }
	/// <summary>Raised with every new notice so a presentation can tell when to show one.</summary>
	public int NoticeSerial { get; set; }
	public string Notice { get; set; } = "";
}

public readonly record struct Outcome(bool Ok, string Message)
{
	public static Outcome Done(string message) => new(true, message);
	public static Outcome Fail(string message) => new(false, message);
}

public sealed record AwaySummary(double Seconds, int Meals, int Drinks, int Accidents, int Illnesses, int ToysBroken, IReadOnlyList<string> Signals);
