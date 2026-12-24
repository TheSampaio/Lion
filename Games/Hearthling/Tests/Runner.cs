using System.Reflection;
using Hearthling.Sim;

namespace Hearthling.Tests;

/// <summary>Names the specification requirements a test proves.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SpecAttribute(params string[] ids) : Attribute
{
	public string[] Ids { get; } = ids;
}

public sealed class AssertionException(string message) : Exception(message);

public static class Assert
{
	public static void True(bool condition, string message) { if (!condition) throw new AssertionException(message); }
	public static void Equal<T>(T expected, T actual, string what) { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new AssertionException($"{what}: expected {expected}, got {actual}."); }
	public static void Near(double expected, double actual, double tolerance, string what) { if (Math.Abs(expected - actual) > tolerance) throw new AssertionException($"{what}: expected {expected} ± {tolerance}, got {actual}."); }
}

/// <summary>Shared setup: the shipped data and a simulation with a hatched pet held still.</summary>
public static class Fixture
{
	public static readonly Catalog Data = Catalog.Load(path => File.ReadAllText(Path.Combine(DataRoot, path)));

	static string DataRoot
	{
		get
		{
			for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
				if (Directory.Exists(Path.Combine(dir.FullName, "Assets", "Data")))
					return Path.Combine(dir.FullName, "Assets");
			throw new DirectoryNotFoundException("Assets/Data was not found above the test binary.");
		}
	}

	public static CreateRequest Request(string species = "puffkin", params string[] traits) => new(species, "Testy", 0, 0, 0, 1, traits);

	/// <summary>A world at noon with a hatched pet.</summary>
	public static Simulation Hatched(string species = "puffkin", ulong seed = 7, params string[] traits)
	{
		var sim = new Simulation(Data, Simulation.NewGame(Data, seed, 12 * Simulation.Hour));
		Assert.True(sim.CreatePet(Request(species, traits)).Ok, "pet creation failed");
		sim.Advance(Simulation.HatchSeconds + 1);
		return sim;
	}

	/// <summary>An adult created straight into the Adult stage at noon, full needs.</summary>
	public static Simulation Adult(string species = "puffkin", ulong seed = 7, params string[] traits)
	{
		var sim = Hatched(species, seed, traits);
		var pet = sim.Pet!;
		pet.BornAt -= 9 * Simulation.Day;
		pet.Care = 60;
		Hold(pet);
		sim.Advance(1);
		Array.Fill(pet.Needs, 100f);
		pet.Moodlets.Clear();
		return sim;
	}

	/// <summary>Occupies the pet with an endless no-op activity so autonomy cannot change its needs.</summary>
	public static void Hold(Pet pet) => pet.Current = new Activity { Id = "idle", Name = "Held", Tag = "idle", Duration = 1e12, Commanded = true };

	/// <summary>Clock time back to noon of the current day, so night rules stay out of a test.</summary>
	public static void Noon(Simulation sim)
	{
		double shift = 12 * Simulation.Hour - sim.TimeOfDay;
		sim.State.ClockOrigin += shift < 0 ? shift + Simulation.Day : shift;
	}
}

public static class Program
{
	public static int Main(string[] args)
	{
		var errors = Fixture.Data.Validate();
		if (errors.Count > 0)
		{
			foreach (string error in errors) Console.WriteLine($"DATA  {error}");
			return 1;
		}
		var tests = typeof(Program).Assembly.GetTypes()
			.SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
			.Select(m => (Method: m, Spec: m.GetCustomAttribute<SpecAttribute>()))
			.Where(t => t.Spec is not null && (args.Length == 0 || args.Any(a => t.Method.Name.Contains(a, StringComparison.OrdinalIgnoreCase) || t.Spec!.Ids.Contains(a))))
			.OrderBy(t => t.Method.DeclaringType!.Name).ThenBy(t => t.Method.Name)
			.ToList();
		int failed = 0;
		var covered = new SortedSet<string>(StringComparer.Ordinal);
		var broken = new HashSet<string>(StringComparer.Ordinal);
		foreach (var (method, spec) in tests)
		{
			try
			{
				method.Invoke(null, null);
				foreach (string id in spec!.Ids) covered.Add(id);
				Console.WriteLine($"PASS  {method.DeclaringType!.Name}.{method.Name} [{string.Join(", ", spec.Ids)}]");
			}
			catch (TargetInvocationException exception)
			{
				failed++;
				broken.UnionWith(spec!.Ids);
				Console.WriteLine($"FAIL  {method.DeclaringType!.Name}.{method.Name} [{string.Join(", ", spec!.Ids)}]: {exception.InnerException?.Message}");
				if (exception.InnerException is not AssertionException)
					Console.WriteLine(string.Join(Environment.NewLine, (exception.InnerException?.StackTrace ?? "").Split('\n').Take(3)));
			}
		}
		covered.ExceptWith(broken);
		Console.WriteLine($"{tests.Count - failed}/{tests.Count} passed. Requirements proven: {covered.Count} ({string.Join(" ", covered)}).");
		return failed == 0 ? 0 : 1;
	}
}
