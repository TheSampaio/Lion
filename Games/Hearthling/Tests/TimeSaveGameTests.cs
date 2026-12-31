using Hearthling.Sim;
using static Hearthling.Tests.Fixture;

namespace Hearthling.Tests;

public static class TimeTests
{
	[Spec("TIME-01")]
	public static void PaceAndOverrideScaleRealTime()
	{
		Assert.Near(30, Simulation.PetSeconds(60, 0.5f, 1), 1e-9, "gentle");
		Assert.Near(120, Simulation.PetSeconds(60, 2, 1), 1e-9, "brisk");
		Assert.Near(3600 * 60, Simulation.PetSeconds(60, 1, 3600), 1e-6, "override");
		Assert.Near(0, Simulation.PetSeconds(-5, 1, 1), 1e-9, "negative time");
		Assert.Equal(0d, Simulation.PetSeconds(1, 1, double.PositiveInfinity), "infinite multiplier");
	}

	[Spec("TIME-02")]
	public static void HourlyEventsDoNotDependOnHowTimeIsSplit()
	{
		var whole = Adult("puffkin", 3);
		var split = Adult("puffkin", 3);
		int a = whole.State.Stats.HourTicks, b = split.State.Stats.HourTicks;
		whole.Advance(3 * Simulation.Hour);
		for (int i = 0; i < 3 * 3600; i++) split.Advance(1);
		Assert.Equal(3, whole.State.Stats.HourTicks - a, "hours in one call");
		Assert.Equal(3, split.State.Stats.HourTicks - b, "hours in one-second calls");
		var days = Adult("puffkin", 3);
		int d = days.State.Stats.DayTicks;
		for (int i = 0; i < 48; i++) days.Advance(Simulation.Hour * 0.5 + 0.25);
		days.Advance(Simulation.Day * 3);
		Assert.Equal(4, days.State.Stats.DayTicks - d, "midnights crossed in uneven calls");
	}

	[Spec("TIME-03")]
	public static void CatchUpClampsAndSummarises()
	{
		var sim = Adult();
		double before = sim.State.Time;
		var summary = sim.CatchUp(-500);
		Assert.Near(before, sim.State.Time, 1e-9, "negative interval");
		summary = sim.CatchUp(90 * Simulation.Day);
		Assert.Near(30 * Simulation.Day, summary.Seconds, 1e-6, "interval capped at 30 days");
		var fresh = Adult("puffkin", 11);
		fresh.Pet!.Current = null;
		var day = fresh.CatchUp(Simulation.Day);
		Assert.True(day.Meals >= 3 && day.Drinks >= 4, $"a day away ate {day.Meals} and drank {day.Drinks}");
	}

	[Spec("TIME-05")]
	public static void TheClockStartsAtLocalTimeAndWeatherRollsAtMidnight()
	{
		var sim = new Simulation(Data, Simulation.NewGame(Data, 5, 21.5 * Simulation.Hour));
		Assert.Near(21.5 * Simulation.Hour, sim.TimeOfDay, 1e-6, "clock origin");
		Assert.True(!sim.IsNight, "21:30 is night");
		sim.Advance(Simulation.Hour);
		Assert.True(sim.IsNight, "22:30 is not night");
		var weathers = new HashSet<string>();
		for (int i = 0; i < 60; i++) { sim.Advance(Simulation.Day); weathers.Add(sim.State.Weather); }
		Assert.True(weathers.Count >= 4, $"only {weathers.Count} weather kinds in 60 days");
	}
}

public static class SaveTests
{
	static string TempDir()
	{
		string dir = Path.Combine(Path.GetTempPath(), "hearthling-tests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		return dir;
	}

	[Spec("SAVE-01", "SAVE-03")]
	public static void SavesRoundTripWithABackup()
	{
		var sim = Adult("glimmoth", 21, "neat", "brave");
		sim.Advance(5 * Simulation.Hour);
		sim.Infect(sim.Pet!, "flea_itch");
		var store = new SaveStore(TempDir(), Data);
		store.Save(sim.State, new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc));
		store.Save(sim.State, new DateTime(2026, 5, 1, 0, 1, 0, DateTimeKind.Utc));
		Assert.True(File.Exists(store.SavePath) && File.Exists(store.BackupPath), "save and backup");
		Assert.True(File.ReadAllText(store.SavePath).Contains("\"SchemaVersion\":1"), "schema version");
		var loaded = store.Load();
		Assert.Equal(LoadSource.Save, loaded.Source, "source");
		Assert.Equal(SaveStore.Serialize(sim.State), SaveStore.Serialize(loaded.State!), "round trip");

		// Equal states, including the generator, evolve identically.
		var again = new Simulation(Data, loaded.State!);
		sim.Advance(10 * Simulation.Hour);
		again.Advance(10 * Simulation.Hour);
		Assert.Equal(SaveStore.Serialize(sim.State), SaveStore.Serialize(again.State), "continued identically");
	}

	[Spec("SAVE-02")]
	public static void CorruptSavesFallBackSafely()
	{
		var store = new SaveStore(TempDir(), Data);
		Assert.Equal(LoadSource.New, store.Load().Source, "missing save");
		var sim = Adult();
		store.Save(sim.State, DateTime.UtcNow);
		store.Save(sim.State, DateTime.UtcNow);
		File.WriteAllText(store.SavePath, "{ not json");
		Assert.Equal(LoadSource.Backup, store.Load().Source, "backup fallback");
		File.WriteAllText(store.BackupPath, "garbage");
		var result = store.Load();
		Assert.True(result.Source == LoadSource.New && File.Exists(store.CorruptPath) && !File.Exists(store.SavePath), "corrupt file kept aside");
		File.WriteAllText(store.SavePath, "{\"SchemaVersion\":99}");
		Assert.Equal(LoadSource.New, store.Load().Source, "a future schema is refused");
	}

	[Spec("SAVE-01", "SAVE-02")]
	public static void RepairingACorruptSaveRetainsTheGoodBackup()
	{
		var store = new SaveStore(TempDir(), Data);
		var sim = Adult();
		store.Save(sim.State, DateTime.UtcNow);
		store.Save(sim.State, DateTime.UtcNow);
		string good = File.ReadAllText(store.BackupPath);
		File.WriteAllText(store.SavePath, good.Replace("\"House\":\"cardboard_box\"", "\"House\":\"missing_house\""));
		Assert.Equal(LoadSource.Backup, store.Load().Source, "a house absent from the catalog must fall back");
		File.WriteAllText(store.SavePath, "{\"SchemaVersion\":1,\"SavedUtc\":\"2026-12-31T00:00:00Z\",\"Home\":null}");
		var loaded = store.Load();
		Assert.Equal(LoadSource.Backup, loaded.Source, "valid JSON with a missing home should fall back");
		store.Save(loaded.State!, DateTime.UtcNow);
		Assert.Equal(good, File.ReadAllText(store.BackupPath), "repair must not overwrite the healthy backup");
		File.WriteAllText(store.SavePath, "bad again");
		Assert.Equal(LoadSource.Backup, store.Load().Source, "backup remains usable after repair");
	}

	[Spec("SAVE-05")]
	public static void TheSaveDirectoryCanBeOverridden()
	{
		Assert.Equal("D:/x", SaveStore.DefaultDirectory("D:/x"), "override");
		Assert.True(SaveStore.DefaultDirectory(null).EndsWith("Hearthling"), "default directory");
	}
}

public static class MinigameTests
{
	[Spec("GAME-02")]
	public static void FinishingARoundPaysAndTiresThePet()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		Array.Fill(pet.Needs, 50f);
		int coins = sim.State.Coins;
		Assert.True(sim.FinishMinigame("treat_catch", 30, 30).Message.StartsWith("New best"), "first best");
		Assert.True(sim.State.Coins == coins + 30 && pet[Need.Fun] == 75 && pet[Need.Social] == 60 && pet[Need.Energy] == 40, "round effects");
		Assert.True(!sim.FinishMinigame("treat_catch", 10, 10).Message.StartsWith("New best"), "a lower score is not a best");
		Assert.Equal(30, sim.State.Best["treat_catch"], "best score");
	}

	[Spec("GAME-01", "HLTH-10")]
	public static void ACollapsedPetCannotPlayOrWork()
	{
		var sim = Adult();
		sim.Pet!.Health = 0;
		sim.Pet.CollapseRemaining = Simulation.Hour;
		Assert.True(!sim.CanPlayMinigame().Ok && !sim.StartWork().Ok, "activities accepted during a collapse");
		Assert.True(sim.EmergencyCare().Ok, "emergency care");
		Assert.True(sim.CanPlayMinigame().Ok && sim.CanWork().Ok, "the recovered pet can play or work");
	}

	[Spec("GAME-03", "GAME-05")]
	public static void TreatCatchPaysWhatIsCaughtAndEndsOnStrikesOrTime()
	{
		var round = new TreatCatchRound(9);
		int expected = 0;
		while (!round.Finished)
		{
			var target = round.Drops.Where(d => !d.Done && d.Kind != DropKind.Pebble && d.Y > TreatCatchRound.CatcherY).OrderBy(d => d.Y).FirstOrDefault();
			int before = round.Caught;
			round.Update(1 / 60f, 0, target?.X);
			if (round.Caught > before) expected = round.Coins;
		}
		Assert.True(round.Time >= TreatCatchRound.Length - 1e-3 || round.Strikes == 3, "round did not end by the rules");
		Assert.Equal(expected, round.Coins, "coins equal the caught treats");
		Assert.True(round.Caught > 10, $"a chasing bot caught only {round.Caught}");

		var same = new TreatCatchRound(9);
		var other = new TreatCatchRound(9);
		for (int i = 0; i < 600; i++) { same.Update(1 / 60f, 1); other.Update(1 / 60f, 1); }
		Assert.True(same.Drops.Count == other.Drops.Count && same.Coins == other.Coins && same.CatcherX == TreatCatchRound.Range, "determinism and range");

		var pebbles = new TreatCatchRound(4);
		while (!pebbles.Finished)
		{
			var rock = pebbles.Drops.Where(d => !d.Done && d.Kind == DropKind.Pebble && d.Y > TreatCatchRound.CatcherY).OrderBy(d => d.Y).FirstOrDefault();
			pebbles.Update(1 / 60f, 0, rock?.X);
		}
		Assert.True(pebbles.Strikes == 3 && pebbles.Time < TreatCatchRound.Length, "three strikes did not end the round early");
	}

	[Spec("GAME-03")]
	public static void TreatCatchStopsScoringOnTheThirdStrike()
	{
		var round = new TreatCatchRound(4);
		for (int i = 0; i < 4; i++)
			round.Drops.Add(new Drop { X = 0, Y = TreatCatchRound.CatcherY + 1, Speed = 300, Kind = DropKind.Pebble });
		round.Drops.Add(new Drop { X = 0, Y = TreatCatchRound.CatcherY + 2, Speed = 300, Kind = DropKind.Golden });
		round.Update(0.1f, 0);
		Assert.Equal(3, round.Strikes, "maximum strikes");
		Assert.Equal(0, round.Coins, "reward after game over");
	}

	[Spec("GAME-03")]
	public static void TreatCatchUsesTheBasketPositionAtTheCrossing()
	{
		var round = new TreatCatchRound(4);
		round.Drops.Add(new Drop { X = 0, Y = TreatCatchRound.CatcherY + 2, Speed = 300, Kind = DropKind.Treat });
		round.Update(0.2f, 1);
		Assert.Equal(1, round.Coins, "treat caught before the moving basket left its path");
		Assert.Equal(0, round.Drops.Count, "caught drops are removed");
	}

	[Spec("GAME-04", "GAME-05")]
	public static void MemoryPairsPaysPairsAndTimeBonus()
	{
		var round = new MemoryPairsRound(17);
		var first = new MemoryPairsRound(17);
		Assert.True(round.Cards.SequenceEqual(first.Cards), "seeded deal");
		Assert.True(round.Cards.GroupBy(c => c).All(g => g.Count() == 2) && round.Cards.Length == 12, "six pairs");
		// One mismatch first: it turns back after the delay.
		int a = 0, b = Array.FindIndex(round.Cards, c => c != round.Cards[0]);
		round.Flip(a); round.Flip(b);
		Assert.True(!round.Flip(5), "a third card flipped during a mismatch");
		round.Update(MemoryPairsRound.HideDelay + 0.01f);
		Assert.True(!round.FaceUp[a] && !round.FaceUp[b], "the mismatch did not turn back");
		for (int pair = 0; pair < MemoryPairsRound.Pairs; pair++)
		{
			// The last pair is found at exactly 30 seconds.
			if (pair == MemoryPairsRound.Pairs - 1) round.Update(30 - round.Time);
			var cards = Enumerable.Range(0, 12).Where(i => round.Cards[i] == pair).ToArray();
			round.Flip(cards[0]); round.Flip(cards[1]);
		}
		Assert.True(round.Finished && round.Found == 6, "the round did not finish");
		Assert.Equal(24 + 6, round.Coins, "pairs and time bonus");
		var late = new MemoryPairsRound(3);
		late.Update(61);
		Assert.True(late.Finished && late.Coins == 0, "timeout");
	}
}
