using Hearthling.Sim;
using static Hearthling.Tests.Fixture;

namespace Hearthling.Tests;

public static class PetTests
{
	static Simulation Empty(ulong seed = 1) => new(Data, Simulation.NewGame(Data, seed, 12 * Simulation.Hour));

	[Spec("PET-01")]
	public static void EverySpeciesCanBeCreatedAndUnknownOnesAreRejected()
	{
		Assert.Equal(5, Data.Species.Count, "species count");
		foreach (var species in Data.Species)
			Assert.True(Empty().CreatePet(Request(species.Id)).Ok, $"creating {species.Id}");
		var sim = Empty();
		Assert.True(!sim.CreatePet(Request("dragon")).Ok, "an unknown species was accepted");
		Assert.True(sim.Pet is null, "a rejected request created a pet");
	}

	[Spec("PET-02")]
	public static void NamesAreValidatedAndRandomNamesAreValid()
	{
		var sim = Empty();
		foreach (string bad in new[] { "", "   ", "ThirteenChars", "Bad!", "Ação" })
			Assert.True(!sim.Validate(Request() with { Name = bad }).Ok, $"name '{bad}' was accepted");
		Assert.True(sim.Validate(Request() with { Name = "  Pip 2  " }).Ok, "a valid padded name was rejected");
		for (int i = 0; i < 200; i++)
		{
			string name = sim.RandomName();
			Assert.True(sim.Validate(Request() with { Name = name }).Ok, $"random name '{name}' is invalid");
		}
	}

	[Spec("PET-03")]
	public static void AppearanceIsRangeChecked()
	{
		var sim = Empty();
		Assert.True(sim.Validate(Request() with { Coat = 7, Pattern = 3, Eyes = 5, Build = 2 }).Ok, "maximum values rejected");
		Assert.True(!sim.Validate(Request() with { Coat = 8 }).Ok, "coat 8 accepted");
		Assert.True(!sim.Validate(Request() with { Pattern = -1 }).Ok, "pattern -1 accepted");
		Assert.True(!sim.Validate(Request() with { Eyes = 6 }).Ok, "eyes 6 accepted");
		Assert.True(!sim.Validate(Request() with { Build = 3 }).Ok, "build 3 accepted");
	}

	[Spec("PET-04")]
	public static void TraitsAreLimitedAndOpposingPairsRejected()
	{
		var sim = Empty();
		Assert.True(sim.Validate(Request("puffkin", "playful", "neat", "social")).Ok, "three compatible traits rejected");
		Assert.True(!sim.Validate(Request("puffkin", "playful", "neat", "social", "brave")).Ok, "four traits accepted");
		Assert.True(!sim.Validate(Request("puffkin", "lazy", "active")).Ok, "opposing traits accepted");
		Assert.True(!sim.Validate(Request("puffkin", "grumpy")).Ok, "unknown trait accepted");
		Assert.True(!sim.Validate(Request("puffkin", "neat", "neat")).Ok, "a duplicated trait accepted");
	}

	[Spec("PET-05", "NEED-05")]
	public static void ANewPetIsAFullEggThatDoesNotChange()
	{
		var sim = Empty();
		sim.CreatePet(Request());
		var pet = sim.Pet!;
		Assert.Equal(LifeStage.Egg, pet.Stage, "stage");
		Assert.True(pet.Needs.All(n => n == 100) && pet.Health == 100 && pet.Weight == 1, "egg did not start full");
		sim.Advance(10 * 60);
		Assert.True(pet.Needs.All(n => n == 100) && pet.Health == 100 && pet.Weight == 1, "egg values changed");
		Assert.Equal(LifeStage.Egg, pet.Stage, "stage after 10 minutes");
	}

	[Spec("PET-06", "LIFE-01")]
	public static void HatchingAssignsDistinctTastesAtFifteenMinutes()
	{
		var sim = Empty();
		sim.CreatePet(Request());
		sim.Advance(Simulation.HatchSeconds - 2);
		Assert.Equal(LifeStage.Egg, sim.Pet!.Stage, "stage just before hatching");
		sim.Advance(3);
		var pet = sim.Pet!;
		Assert.Equal(LifeStage.Baby, pet.Stage, "stage after hatching");
		Assert.Equal(2, pet.Likes.Count, "likes");
		Assert.Equal(1, pet.Dislikes.Count, "dislikes");
		var all = pet.Likes.Concat(pet.Dislikes).ToList();
		Assert.True(all.Distinct().Count() == 3, "tastes are not distinct");
		Assert.True(all.All(f => Data.Item(f).Category is ItemCategory.Food or ItemCategory.Snack), "a taste is not a food");
	}

	[Spec("PET-07", "PET-01")]
	public static void LifespanIsSeededWithinTenPercentAndCreationIsDeterministic()
	{
		var a = Empty(42); a.CreatePet(Request("emberkit"));
		var b = Empty(42); b.CreatePet(Request("emberkit"));
		Assert.Equal(a.Pet!.BaseLifespanDays, b.Pet!.BaseLifespanDays, "same seed lifespan");
		for (ulong seed = 1; seed < 60; seed++)
		{
			var sim = Empty(seed);
			sim.CreatePet(Request("emberkit"));
			Assert.True(sim.Pet!.BaseLifespanDays is >= 34 * 0.9f and <= 34 * 1.1f, $"lifespan {sim.Pet.BaseLifespanDays}");
		}
	}
}

public static class NeedTests
{
	[Spec("NEED-01", "NEED-02")]
	public static void AwakeNeedsDropAtTheirScaledRates()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		sim.State.Weather = "mild";
		sim.Advance(Simulation.Hour);
		Assert.Near(91, pet[Need.Hunger], 0.01, "hunger after 1 h");
		Assert.Near(88, pet[Need.Thirst], 0.01, "thirst after 1 h");
		Assert.Near(94, pet[Need.Energy], 0.01, "energy after 1 h");
		Assert.Near(96, pet[Need.Hygiene], 0.01, "hygiene after 1 h");

		var snout = Adult("snoutling");
		snout.State.Weather = "mild";
		snout.Advance(Simulation.Hour);
		Assert.Near(100 - 9 * 1.2, snout.Pet![Need.Hunger], 0.01, "snoutling hunger");

		var glutton = Adult("puffkin", 7, "glutton");
		glutton.State.Weather = "mild";
		glutton.Advance(Simulation.Hour);
		Assert.Near(100 - 9 * 1.25, glutton.Pet![Need.Hunger], 0.01, "glutton hunger");

		pet.Needs[(int)Need.Hunger] = 2;
		sim.Advance(Simulation.Hour);
		Assert.Equal(0f, pet[Need.Hunger], "hunger clamps at 0");
	}

	[Spec("NEED-03")]
	public static void SleepHalvesNeedsAndRestoresEnergyByBedQuality()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		sim.State.Weather = "mild";
		pet.Current = null;
		pet.Needs[(int)Need.Energy] = 20;
		Assert.True(sim.Sleep().Ok, "sleep command");
		sim.Advance(Simulation.Hour);
		float quality = Data.Item("straw_bed").RestQuality;
		Assert.Near(20 + 14 * quality, pet[Need.Energy], 0.01, "energy after 1 h of sleep");
		Assert.Near(100 - 4.5, pet[Need.Hunger], 0.01, "hunger while asleep");
		Assert.Near(96, pet[Need.Hygiene], 0.01, "hygiene keeps its rate while asleep");
	}

	[Spec("NEED-04")]
	public static void ComfortMovesTowardItsTarget()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		sim.State.Weather = "mild";
		float target = sim.ComfortTarget(pet);
		Assert.Near(35, target, 0.01, "starter comfort target");
		sim.Advance(Simulation.Hour);
		Assert.Near(90, pet[Need.Comfort], 0.01, "comfort after 1 h");
		sim.State.Weather = "cold";
		Assert.Near(15, sim.ComfortTarget(pet), 0.01, "cold weather target");
		sim.Home.Owned.Add("wool_scarf");
		sim.Equip("wool_scarf");
		Assert.Near(35 + 2 - 5, sim.ComfortTarget(pet), 0.01, "a warm scarf in the cold");
	}

	[Spec("NEED-06")]
	public static void MoodIsTheWeightedNeedMeanWithBands()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		Array.Fill(pet.Needs, 50f);
		Assert.Near(50, sim.Mood(pet), 0.01, "mood at 50 needs");
		sim.Infect(pet, "sniffles");
		Assert.Near(40, sim.Mood(pet), 0.01, "mood when ill");
		Assert.Equal(MoodBand.Elated, Simulation.BandOf(80), "band 80");
		Assert.Equal(MoodBand.Happy, Simulation.BandOf(60), "band 60");
		Assert.Equal(MoodBand.Fine, Simulation.BandOf(40), "band 40");
		Assert.Equal(MoodBand.Sad, Simulation.BandOf(20), "band 20");
		Assert.Equal(MoodBand.Miserable, Simulation.BandOf(19.9f), "band 19.9");
	}

	[Spec("NEED-07")]
	public static void MoodletsRefreshScaleAndExpire()
	{
		var sim = Adult("puffkin", 7, "sensitive");
		var pet = sim.Pet!;
		sim.AddMoodlet(pet, "treat", "Treat", 10, 1);
		sim.Advance(1800);
		sim.AddMoodlet(pet, "treat", "Treat", 10, 1);
		Assert.Equal(1, pet.Moodlets.Count(m => m.Id == "treat"), "moodlet count after refresh");
		Assert.Near(15, pet.Moodlets[0].Value, 0.01, "sensitive scaling");
		Assert.Near(Simulation.Hour, pet.Moodlets[0].Remaining, 0.01, "refreshed time");
		sim.Advance(Simulation.Hour + 1);
		Assert.Equal(0, pet.Moodlets.Count, "moodlet expired");
	}

	[Spec("NEED-08")]
	public static void ConditionMoodletsFollowTheirConditions()
	{
		var sim = Adult("puffkin", 7, "neat");
		var pet = sim.Pet!;
		pet.Needs[(int)Need.Hygiene] = 10;
		sim.Home.Mess = 1;
		var ids = sim.ConditionMoodlets(pet).Select(m => m.Id).ToList();
		Assert.True(ids.Contains("dirty") && ids.Contains("messy_home"), "dirty and messy moodlets missing");
		pet.Needs[(int)Need.Hygiene] = 90;
		sim.Home.Mess = 0;
		Assert.True(sim.ConditionMoodlets(pet).All(m => m.Id is not ("dirty" or "messy_home")), "moodlets outlived their condition");
		var sloppy = Adult("puffkin", 7, "sloppy");
		sloppy.Pet!.Needs[(int)Need.Hygiene] = 10;
		Assert.True(sloppy.ConditionMoodlets(sloppy.Pet).All(m => m.Id != "dirty"), "a sloppy pet minded dirt");
	}

	[Spec("NEED-09", "ITEM-02")]
	public static void FoodAddsWeightAndEnergyBurnsIt()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		pet.Current = null;
		pet.Needs[(int)Need.Hunger] = 30;
		sim.Home.Stock["gourmet_feast"] = 1;
		Assert.True(sim.Command(CommandKind.Feed, "gourmet_feast").Ok, "feed command");
		float before = pet.Weight;
		Hold(pet);
		Assert.True(sim.Home.Count("gourmet_feast") == 0, "feast not consumed");
		pet.Current = new Activity { Id = "feed", Duration = 12, Refills = new float[8], Weight = Data.Item("gourmet_feast").Weight, Commanded = true };
		sim.Advance(12);
		Assert.Near(before + 0.022, pet.Weight, 0.001, "weight after a feast");
		Hold(pet);
		float heavy = pet.Weight;
		sim.Advance(Simulation.Hour);
		Assert.Near(heavy - 6 * 0.0006, pet.Weight, 0.0001, "weight after an hour awake");
		pet.Weight = 1.3f;
		Assert.Equal(WeightClass.Overweight, Simulation.WeightOf(pet), "overweight class");
		pet.Weight = 1.5f;
		Assert.Equal(WeightClass.Obese, Simulation.WeightOf(pet), "obese class");
		pet.Weight = 0.8f;
		Assert.Equal(WeightClass.Underweight, Simulation.WeightOf(pet), "underweight class");
	}
}
