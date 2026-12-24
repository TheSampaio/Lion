using Hearthling.Sim;
using static Hearthling.Tests.Fixture;

namespace Hearthling.Tests;

public static class HealthTests
{
	[Spec("HLTH-01", "HLTH-02")]
	public static void HealthRecoversWhenCaredForAndDropsWhenStarving()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		pet.Health = 50;
		sim.Advance(Simulation.Hour);
		Assert.Near(52, pet.Health, 0.05, "regeneration");
		pet.Weight = 0.8f;
		sim.Advance(Simulation.Hour);
		Assert.Near(53, pet.Health, 0.05, "underweight regeneration");
		pet.Weight = 1;
		pet.Needs[(int)Need.Hunger] = 0;
		pet.Needs[(int)Need.Thirst] = 0;
		sim.Advance(Simulation.Hour);
		Assert.Near(43, pet.Health, 0.05, "starving and dehydrated");
	}

	[Spec("HLTH-03")]
	public static void IllnessChanceMultipliesRiskFactors()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		sim.State.Weather = "mild";
		Assert.Near(0.004, sim.IllnessChance(pet), 1e-6, "base chance");
		pet.Needs[(int)Need.Hygiene] = 10;
		pet.Needs[(int)Need.Hunger] = 10;
		sim.Home.Mess = 1;
		Assert.Near(0.004 * 3 * 2 * 2, sim.IllnessChance(pet), 1e-6, "hygiene, hunger and mess");
		pet.VaccineUntil = sim.State.Time + Simulation.Day;
		Assert.Near(0.004 * 3 * 2 * 2 * 0.5, sim.IllnessChance(pet), 1e-6, "vaccinated");

		// Over many hours of filth, illness does start, and only illnesses with base weight or a matching cause.
		int sick = 0;
		for (ulong seed = 1; seed <= 40; seed++)
		{
			var s = Adult("puffkin", seed);
			var p = s.Pet!;
			s.Home.Mess = 3;
			p.Needs[(int)Need.Hygiene] = 0;
			for (int h = 0; h < 48 && p.Illness is null; h++) { p.Needs[(int)Need.Hygiene] = 0; Hold(p); s.Advance(Simulation.Hour); }
			if (p.Illness is { } illness)
			{
				sick++;
				Assert.True(illness.Id is not ("fever" or "sprain"), $"onset picked {illness.Id}");
			}
		}
		Assert.True(sick > 20, $"only {sick} of 40 filthy pets fell ill in 48 h");
	}

	[Spec("HLTH-04", "HLTH-05")]
	public static void SeverityGrowsDrainsHealthAndSelfHealsWhileResting()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		sim.Infect(pet, "tummy_bug", 49);
		sim.Advance(Simulation.Hour);
		Assert.Near(52, pet.Illness!.Severity, 0.01, "growth");
		Assert.Near(100 - 9 * 0.5, pet[Need.Hunger], 0.01, "tummy bug halves hunger");
		float health = pet.Health;
		sim.Advance(Simulation.Hour);
		Assert.True(pet.Health < health - 2, "severe illness did not drain health");

		var sleeper = Adult();
		var p = sleeper.Pet!;
		sleeper.Infect(p, "sniffles", 6);
		p.Needs[(int)Need.Energy] = 30;
		p.Current = null;
		sleeper.Sleep();
		sleeper.Advance(2 * Simulation.Hour);
		Assert.True(p.Illness is null, "sniffles did not heal during sleep");

		var gloomy = Adult();
		gloomy.Infect(gloomy.Pet!, "gloom", 5);
		gloomy.Advance(Simulation.Hour);
		Assert.True(gloomy.Pet!.Illness is null, "gloom did not lift with fun and social high");
	}

	[Spec("HLTH-06")]
	public static void OnlyTheMatchingMedicineCures()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		sim.Infect(pet, "tummy_bug");
		sim.Home.Stock["cough_syrup"] = 1;
		sim.Home.Stock["tummy_tonic"] = 1;
		var wrong = sim.GiveMedicine("cough_syrup");
		Assert.True(!wrong.Ok && wrong.Message == "That medicine does not help." && pet.Illness is not null, "wrong medicine");
		Assert.Equal(0, sim.Home.Count("cough_syrup"), "wrong medicine consumed");
		Assert.True(sim.GiveMedicine("tummy_tonic").Ok && pet.Illness is null, "right medicine");
		Assert.True(pet.Moodlets.Any(m => m.Id == "better"), "feeling better moodlet");
	}

	[Spec("HLTH-07")]
	public static void UntreatedSnifflesBecomeFever()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		sim.Infect(pet, "sniffles", 99);
		sim.Advance(Simulation.Hour);
		Assert.Equal("fever", pet.Illness!.Id, "escalation");
		Assert.Near(40, pet.Illness.Severity, 3.01, "fever severity");
	}

	[Spec("HLTH-08")]
	public static void TheVetDiagnosesTreatsAndVaccinates()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		sim.Infect(pet, "flea_itch");
		Assert.Equal("Unwell", sim.IllnessLabel(pet), "undiagnosed label");
		Assert.True(sim.Diagnose().Message.Contains("Flea Shampoo"), "diagnosis names the cure");
		Assert.Equal("Flea Itch", sim.IllnessLabel(pet), "diagnosed label");
		sim.State.Coins = 100;
		Assert.True(!sim.Treat().Ok && pet.Illness is not null, "treatment without enough coins");
		sim.State.Coins = 400;
		Assert.True(sim.Treat().Ok && pet.Illness is null && sim.State.Coins == 250, "treatment");
		Assert.True(sim.Vaccinate().Ok && sim.State.Coins == 130, "vaccine");
		Assert.True(!sim.Vaccinate().Ok, "vaccine twice");
	}

	static Simulation Collapsed()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		pet.Health = 0.5f;
		pet.Needs[(int)Need.Hunger] = 0;
		pet.Needs[(int)Need.Thirst] = 0;
		sim.Advance(Simulation.Hour);
		Assert.True(pet.Collapsed, "the pet did not collapse");
		return sim;
	}

	[Spec("HLTH-09", "HLTH-10")]
	public static void CollapseStartsACountdownAndEmergencyCareEndsIt()
	{
		var sim = Collapsed();
		var pet = sim.Pet!;
		Assert.True(sim.Signals()[0] == "Collapse", "collapse signal first");
		Assert.True(pet.CollapseRemaining <= 24 * Simulation.Hour && pet.CollapseRemaining > 23 * Simulation.Hour, "countdown");
		int coins = sim.State.Coins;
		Assert.True(sim.EmergencyCare().Ok, "first emergency");
		Assert.True(!pet.Collapsed && pet.Health == 30 && pet[Need.Hunger] >= 50 && sim.State.Coins == coins, "first emergency is free");
		pet.Health = 0;
		pet.CollapseRemaining = 10;
		sim.State.Coins = 100;
		Assert.True(sim.EmergencyCare().Ok && sim.State.Coins == 100 - 250, "a later emergency puts the wallet into debt");
	}

	[Spec("HLTH-11", "TIME-04")]
	public static void NeglectKillsOnlineButNeverOnAnUnseenCollapseOffline()
	{
		var offline = Collapsed();
		offline.CatchUp(10 * Simulation.Day);
		Assert.True(!offline.Pet!.Dead, "an unseen collapse killed the pet offline");
		Assert.Near(6 * Simulation.Hour, offline.Pet.CollapseRemaining, 61, "grace stops at 6 hours");

		offline.MarkCollapseSeen();
		offline.CatchUp(7 * Simulation.Hour);
		Assert.True(offline.Pet.Dead && offline.Pet.Cause == DeathCause.Neglect, "a seen collapse did not run offline");

		var online = Collapsed();
		online.Advance(25 * Simulation.Hour);
		Assert.True(online.Pet!.Dead && online.Pet.Cause == DeathCause.Neglect, "online neglect death");
		Assert.Equal(DeathCause.Neglect, online.State.Memorial[^1].Cause, "memorial cause");
	}

	[Spec("HLTH-12", "HLTH-13", "LIFE-06")]
	public static void ElderDiesOfOldAgeWhenFallingAsleep()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		pet.Care = 50;
		double lifespan = sim.EffectiveLifespanDays(pet);
		Assert.Near(pet.BaseLifespanDays * 1.0, lifespan, 1e-6, "effective lifespan at care 50");
		pet.Care = 100;
		Assert.Near(pet.BaseLifespanDays * 1.2, sim.EffectiveLifespanDays(pet), 1e-6, "effective lifespan at care 100");
		pet.BornAt = sim.State.Time - (sim.EffectiveLifespanDays(pet) + 0.1) * Simulation.Day;
		sim.Advance(1);
		Assert.Equal(LifeStage.Elder, pet.Stage, "elder stage");
		Assert.True(!pet.Dead, "died while awake");
		pet.Current = null;
		sim.Sleep();
		Assert.True(pet.Dead && pet.Cause == DeathCause.OldAge, "did not die of old age on falling asleep");
		Assert.Equal(pet.Name, sim.State.Memorial[^1].Name, "memorial entry");
	}

	[Spec("HLTH-14", "AUTO-05")]
	public static void AnUncaredForPetSurvivesAtLeastThirtySixHours()
	{
		for (ulong seed = 1; seed <= 10; seed++)
		{
			var sim = Adult("puffkin", seed);
			sim.Home.Bowl.Clear();
			sim.Home.Water = 0;
			sim.Pet!.Current = null;
			sim.Advance(36 * Simulation.Hour);
			Assert.True(!sim.Pet.Dead, $"seed {seed}: died within 36 hours");
			Assert.True(sim.Signals().Contains("FoodBowlEmpty") || sim.Pet.Collapsed, $"seed {seed}: no begging signal");
		}
	}
}

public static class LifeTests
{
	[Spec("LIFE-01", "LIFE-02", "LIFE-03", "LIFE-04", "LIFE-08", "AUTO-01")]
	public static void AWellKeptLifeReachesEveryStageAndEndsOfOldAge()
	{
		var sim = new Simulation(Data, Simulation.NewGame(Data, 99, 8 * Simulation.Hour));
		sim.CreatePet(Request("glimmoth", "neat"));
		var seen = new List<LifeStage>();
		sim.Home.Owned.Add("squeaky_duck");
		sim.Home.Durability["squeaky_duck"] = 100000;
		for (int hour = 0; hour < 60 * 24 && !sim.Pet!.Dead; hour++)
		{
			var pet = sim.Pet;
			if (!seen.Contains(pet.Stage)) seen.Add(pet.Stage);
			// A diligent keeper: bowls topped up, clean house, a bath and medicine when needed.
			sim.Home.Stock["kibble"] = 10;
			sim.FillBowl();
			sim.FillWater();
			sim.Clean();
			if (pet.Stage != LifeStage.Egg)
			{
				if (pet[Need.Hygiene] < 40) { sim.Home.Stock["soap"] = 3; sim.Command(CommandKind.Bathe, "soap"); }
				if (pet[Need.Social] < 60) sim.Command(CommandKind.Pet);
				if (pet.Illness is not null) { sim.State.Coins = Math.Max(sim.State.Coins, 200); sim.Treat(); }
				if (pet.Collapsed) sim.EmergencyCare();
			}
			sim.Advance(Simulation.Hour);
		}
		var final = sim.Pet!;
		Assert.True(final.Dead, $"the pet was still alive after 60 days ({final.Stage})");
		Assert.Equal(DeathCause.OldAge, final.Cause, "cause of death");
		Assert.True(seen.SequenceEqual([LifeStage.Egg, LifeStage.Baby, LifeStage.Child, LifeStage.Teen, LifeStage.Adult, LifeStage.Elder]), $"stages seen: {string.Join(",", seen)}");
		Assert.True(final.CareSamples > 24 * 20, "care was not sampled hourly");
		Assert.True(final.Form != Form.None, "no adult form");
		Assert.True(final.Care >= 45, $"a diligent keeper scored only {final.Care:0} care");
		Assert.True(sim.State.Log.Any(l => l.Text.Contains("grew into")), "no stage events");
	}

	[Spec("LIFE-04")]
	public static void AdultFormFollowsCare()
	{
		foreach (var (care, form) in new[] { (80f, Form.Radiant), (60f, Form.Plain), (30f, Form.Scruffy) })
		{
			var sim = Hatched();
			var pet = sim.Pet!;
			pet.Care = care;
			pet.CareSamples = 1000;
			pet.BornAt -= 8.01 * Simulation.Day;
			Hold(pet);
			sim.Advance(1);
			Assert.Equal(form, pet.Form, $"form at care {care}");
		}
		var radiant = Adult();
		radiant.Pet!.Form = Form.Radiant;
		Array.Fill(radiant.Pet.Needs, 50f);
		Assert.Near(60, radiant.Mood(radiant.Pet), 0.01, "radiant mood bonus");
	}

	[Spec("LIFE-05", "GAME-01")]
	public static void StagesGateMinigamesAndWork()
	{
		var baby = Hatched();
		Assert.True(!baby.CanPlayMinigame().Ok, "a baby may play minigames");
		Assert.True(!baby.CanWork().Ok, "a baby may work");
		var child = Hatched();
		child.Pet!.BornAt -= 1.1 * Simulation.Day;
		Hold(child.Pet);
		child.Advance(1);
		Array.Fill(child.Pet.Needs, 100f);
		Assert.True(child.CanPlayMinigame().Ok, "a child may not play");
		Assert.True(!child.CanWork().Ok, "a child may work");
		child.Pet.Needs[(int)Need.Energy] = 10;
		Assert.True(!child.CanPlayMinigame().Ok, "a tired child may play");
		var adult = Adult();
		Assert.True(adult.CanWork().Ok, "an adult may not work");
	}

	[Spec("LIFE-07")]
	public static void ANewGenerationCarriesHalfTheCoinsAndEveryItem()
	{
		var sim = Adult();
		sim.State.Coins = 301;
		sim.Home.Owned.Add("cottage");
		sim.Home.Stock["cough_syrup"] = 2;
		Assert.True(!sim.StartNewGeneration(Request()).Ok, "a living pet was replaced");
		sim.Pet!.Health = 0; sim.Pet.CollapseRemaining = 1; sim.Pet.CollapseSeen = true;
		sim.Pet.Needs[(int)Need.Hunger] = 0;
		sim.Advance(60);
		Assert.True(sim.Pet.Dead, "setup death");
		Assert.True(sim.StartNewGeneration(Request("burrowbun") with { Name = "Second" }).Ok, "new generation");
		Assert.Equal(150, sim.State.Coins, "half the coins");
		Assert.Equal(2, sim.State.Generation, "generation");
		Assert.True(sim.Home.Owned.Contains("cottage") && sim.Home.Count("cough_syrup") == 2, "items carried over");
		Assert.Equal(LifeStage.Egg, sim.Pet!.Stage, "the new pet is an egg");

		var broke = Adult();
		broke.State.Coins = -200;
		broke.Pet!.Health = 0; broke.Pet.CollapseRemaining = 1; broke.Pet.CollapseSeen = true; broke.Pet.Needs[(int)Need.Hunger] = 0;
		broke.Advance(60);
		broke.StartNewGeneration(Request());
		Assert.Equal(0, broke.State.Coins, "debt is cleared");
	}
}
