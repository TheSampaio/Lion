using Hearthling.Sim;
using static Hearthling.Tests.Fixture;

namespace Hearthling.Tests;

public static class AutonomyTests
{
	[Spec("AUTO-01", "AUTO-02", "AUTO-03")]
	public static void AThirstyPetDrinksFromAStockedBowl()
	{
		for (ulong seed = 1; seed <= 20; seed++)
		{
			var sim = Adult("puffkin", seed);
			var pet = sim.Pet!;
			pet.Needs[(int)Need.Thirst] = 10;
			pet.Current = null;
			int water = sim.Home.Water;
			sim.Advance(1);
			Assert.Equal("drink", pet.Current?.Id, $"seed {seed}: chosen activity");
			Assert.Equal(water - 1, sim.Home.Water, "water used");
		}
	}

	[Spec("AUTO-03", "AUTO-05")]
	public static void AnEmptyBowlRaisesASignalAndIsNeverEatenFrom()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		sim.Home.Bowl.Clear();
		pet.Needs[(int)Need.Hunger] = 15;
		Assert.True(sim.Advertise(pet).All(a => a.Activity != "eat"), "eat advertised from an empty bowl");
		Assert.True(sim.Signals().Contains("FoodBowlEmpty"), "no FoodBowlEmpty signal");
		sim.Home.Water = 0; pet.Needs[(int)Need.Thirst] = 10;
		pet.Needs[(int)Need.Hygiene] = 10; sim.Home.Mess = 1;
		pet.Needs[(int)Need.Social] = 10; pet.Needs[(int)Need.Fun] = 10;
		sim.Infect(pet, "sniffles");
		var signals = sim.Signals();
		foreach (string s in new[] { "Unwell", "WaterBowlEmpty", "Dirty", "Mess", "Lonely", "Bored" })
			Assert.True(signals.Contains(s), $"missing signal {s}");
	}

	[Spec("AUTO-03", "AUTO-11")]
	public static void AdvertisementsFollowTheHomeAndTraits()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		pet.Needs[(int)Need.Energy] = 50;
		var ids = sim.Advertise(pet).Select(a => a.Activity).ToList();
		Assert.True(ids.Contains("sleep") && ids.Contains("nap_floor") && ids.Contains("relief") && ids.Contains("wander"), "base offers missing");
		Assert.True(!ids.Contains("play_toy") && !ids.Contains("groom") && !ids.Contains("raid_snacks"), "unearned offers present");
		var neat = Adult("puffkin", 7, "neat", "glutton");
		neat.Home.Owned.Add("yarn_ball"); neat.Home.Durability["yarn_ball"] = 3;
		neat.Home.Stock["cookie"] = 2;
		neat.Pet!.Needs[(int)Need.Hunger] = 50;
		neat.Pet.Needs[(int)Need.Hygiene] = 40;
		var more = neat.Advertise(neat.Pet).Select(a => a.Activity).ToList();
		Assert.True(more.Contains("play_toy") && more.Contains("groom") && more.Contains("raid_snacks"), "trait and toy offers missing");
	}

	[Spec("AUTO-04")]
	public static void AutonomyNeverDoesPlayerOnlyWork()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		pet.Current = null;
		sim.Home.Mess = 2;
		sim.Home.Stock["cough_syrup"] = 1;
		sim.Infect(pet, "sniffles");
		int coins = sim.State.Coins;
		var stock = new Dictionary<string, int>(sim.Home.Stock);
		sim.Advance(2 * Simulation.Day);
		Assert.True(sim.Home.Mess >= 2, "the pet cleaned");
		Assert.Equal(stock.GetValueOrDefault("cough_syrup"), sim.Home.Count("cough_syrup"), "the pet took medicine");
		Assert.Equal(stock.GetValueOrDefault("kibble"), sim.Home.Count("kibble"), "the pet refilled its bowl");
		Assert.Equal(coins, sim.State.Coins, "the pet spent coins");
		Assert.True(pet.Equipped.Count == 0 && pet.WorkedDay < 0, "the pet dressed or worked");
		var autonomous = Data.Activities.Where(a => a.Autonomous).Select(a => a.Id).ToHashSet();
		Assert.True(!autonomous.Overlaps(["feed", "give_drink", "pet", "play_together", "bathe", "work"]), "player activities are marked autonomous");
	}

	[Spec("AUTO-06")]
	public static void NightFavoursSleepAndMorningWakes()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		sim.State.ClockOrigin += 23 * Simulation.Hour - sim.TimeOfDay;
		pet.Needs[(int)Need.Energy] = 50;
		var offers = sim.Advertise(pet);
		var sleepScore = offers.First(o => o.Activity == "sleep").Score;
		Assert.True(sleepScore >= offers.Where(o => o.Tag != "rest").Max(o => o.Score), "sleep is not favoured at night");
		pet.Current = null;
		sim.Sleep();
		sim.Advance(7 * Simulation.Hour);
		Assert.True(pet.Asleep, "woke during the night");
		sim.Advance(1.5 * Simulation.Hour);
		Assert.True(!pet.Asleep || pet.Dead, "did not wake in the morning");
	}

	[Spec("AUTO-07", "AUTO-08")]
	public static void ExhaustionAndAFullBladderHaveConsequences()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		pet.Needs[(int)Need.Energy] = 0.01f;
		sim.Advance(10);
		Assert.True(pet.Asleep && pet.Current!.Id == "nap_floor", "an exhausted pet stayed awake");
		Hold(pet);
		pet.Needs[(int)Need.Bladder] = 0.01f;
		float hygiene = pet[Need.Hygiene];
		sim.Advance(10);
		Assert.True(sim.Home.Mess == 1 && pet[Need.Bladder] == 100 && pet[Need.Hygiene] <= hygiene - 19.9f, "accident effects");
		Assert.True(pet.Moodlets.Any(m => m.Id == "embarrassed") && sim.State.Stats.Accidents == 1, "accident moodlet and count");
	}

	[Spec("AUTO-09")]
	public static void CommandsQueueAndCanBeRefused()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		pet.Current = null;
		Assert.True(sim.Command(CommandKind.Pet).Ok, "first command");
		Assert.Equal("pet", pet.Current?.Id, "a command interrupts autonomy");
		sim.Command(CommandKind.Pet); sim.Command(CommandKind.Pet); sim.Command(CommandKind.Pet);
		Assert.True(!sim.Command(CommandKind.Pet).Ok, "the queue took a fourth command");
		Assert.Equal(0.0, sim.RefusalOdds(pet, new Command { Kind = CommandKind.Pet }).Chance, "refusal at good mood");
		Array.Fill(pet.Needs, 0f);
		pet.Moodlets.Clear();
		Assert.Near(0.5, sim.RefusalOdds(pet, new Command { Kind = CommandKind.Bathe }).Chance, 0.15, "refusal at a terrible mood");
		var picky = Adult("puffkin", 7, "picky");
		var p = picky.Pet!;
		var disliked = p.Dislikes[0];
		Assert.Equal(1.0, picky.RefusalOdds(p, new Command { Kind = CommandKind.Feed, ItemId = disliked }).Chance, "picky refusal");
		p.Current = null;
		picky.Home.Stock[disliked] = 1;
		var refused = picky.Command(CommandKind.Feed, disliked);
		Assert.True(!refused.Ok && refused.Message.Contains("refuses"), "the immediate outcome must show the refusal");
		Assert.Equal(1, picky.Home.Count(disliked), "a refused food was consumed");
		Assert.True(picky.State.Stats.Refusals == 1 && picky.State.Notice.Contains("refuses"), "refusal reported");
	}

	[Spec("AUTO-10")]
	public static void ToysWearOutAndBreak()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		sim.Buy("yarn_ball");
		sim.Home.Durability["yarn_ball"] = 2;
		pet.Current = null;
		sim.Command(CommandKind.Play, "yarn_ball");
		Assert.Equal(1, sim.Home.Durability["yarn_ball"], "durability after one use");
		Hold(pet); pet.Current = null;
		sim.Command(CommandKind.Play, "yarn_ball");
		Assert.True(!sim.Home.Owned.Contains("yarn_ball") && sim.State.Stats.ToysBroken == 1, "the toy did not break");
	}

	[Spec("AUTO-12")]
	public static void RefillsArriveInProportionToProgress()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		pet.Current = null;
		pet.Needs[(int)Need.Social] = 50;
		sim.Command(CommandKind.Pet);
		sim.Advance(4);
		Assert.Near(50 + 7.5, pet[Need.Social], 0.05, "half of a petting");
		sim.Advance(4);
		Assert.Near(65, pet[Need.Social], 0.05, "a whole petting");
	}

	[Spec("AUTO-13", "ECON-05")]
	public static void WorkTakesThePetAwayAndPays()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		pet.Current = null;
		int coins = sim.State.Coins;
		Assert.True(sim.StartWork().Ok, "start work");
		Assert.True(!sim.Command(CommandKind.Pet).Ok, "commands accepted while away");
		float fun = pet[Need.Fun];
		sim.Advance(Simulation.Hour);
		Assert.Near(fun - 8 * 1.5, pet[Need.Fun], 0.05, "fun at work");
		sim.Advance(Simulation.Hour + 1);
		Assert.Equal(coins + 60, sim.State.Coins, "pay");
		Assert.True(!pet.Away, "still at work");
		Assert.True(!sim.CanWork().Ok, "worked twice in a day");
	}

	[Spec("AUTO-09")]
	public static void UnknownToysAreRefusedWithoutInterruptingThePet()
	{
		var sim = Adult();
		var current = sim.Pet!.Current;
		var result = sim.Command(CommandKind.Play, "missing_toy");
		Assert.True(!result.Ok && sim.Pet.Current == current && sim.Pet.Queue.Count == 0, "an unknown toy must be refused before queueing");
	}

	[Spec("AUTO-01", "AUTO-03", "ITEM-04")]
	public static void AStockedHomeKeepsThePetWellForTwoDays()
	{
		for (ulong seed = 1; seed <= 6; seed++)
		{
			var sim = Adult("puffkin", seed);
			var pet = sim.Pet!;
			sim.State.Coins = 2000;
			sim.Buy("auto_feeder"); sim.Buy("fountain"); sim.Buy("squeaky_duck");
			sim.Place("auto_feeder"); sim.Place("fountain");
			sim.Home.Stock["kibble"] = 20;
			sim.FillBowl(); sim.FillWater();
			pet.Current = null;
			sim.Advance(2 * Simulation.Day);
			Assert.True(!pet.Dead && pet.Health > 50, $"seed {seed}: health {pet.Health:0} after two days alone");
		}
	}
}

public static class EconomyTests
{
	[Spec("ECON-01", "ECON-02")]
	public static void BuyingChecksCoinsAndUniqueness()
	{
		var sim = Adult();
		Assert.Equal(150, Simulation.NewGame(Data, 1, 0).Coins, "starting coins");
		sim.State.Coins = 20;
		var stock = new Dictionary<string, int>(sim.Home.Stock);
		Assert.True(!sim.Buy("gourmet_feast").Ok && sim.State.Coins == 20 && sim.Home.Stock.Count == stock.Count, "short purchase changed state");
		Assert.True(sim.Buy("soap").Ok && sim.State.Coins == 10 && sim.Home.Count("soap") == stock["soap"] + 3, "soap gives three uses");
		sim.State.Coins = 500;
		Assert.True(sim.Buy("cushion_bed").Ok && !sim.Buy("cushion_bed").Ok, "a unique item was bought twice");
		sim.State.Coins = -5;
		Assert.True(!sim.Buy("kibble").Ok, "bought while in debt");
	}

	[Spec("ECON-03")]
	public static void SellingReturnsFortyPercentWithLimits()
	{
		var sim = Adult();
		sim.State.Coins = 1000;
		sim.Buy("puzzle_cube");
		int coins = sim.State.Coins;
		Assert.True(sim.Sell("puzzle_cube").Ok && sim.State.Coins == coins + 36, "toy resale");
		Assert.True(!sim.Sell("straw_bed").Ok, "sold a starter item");
		sim.Buy("cushion_bed"); sim.Place("cushion_bed");
		Assert.True(!sim.Sell("cushion_bed").Ok, "sold placed furniture");
		sim.Buy("party_hat"); sim.Equip("party_hat");
		Assert.True(!sim.Sell("party_hat").Ok, "sold worn clothing");
		Assert.True(!sim.Sell("cardboard_box").Ok, "sold the starter house");
	}

	[Spec("ECON-03")]
	public static void ConsumableResaleIsBasedOnOneUse()
	{
		var sim = Adult();
		sim.Home.Stock.Remove("soap");
		int coins = sim.State.Coins;
		Assert.True(sim.Buy("soap").Ok, "purchase soap");
		for (int i = 0; i < 3; i++) Assert.True(sim.Sell("soap").Ok, "sell one use");
		Assert.Equal(coins - 10 + 3, sim.State.Coins, "the pack costs 10 and each use resells for 1");
		Assert.Equal(0, sim.Home.Count("soap"), "all uses sold");
	}

	[Spec("ECON-04")]
	public static void DailyAllowanceStreaks()
	{
		var sim = Adult();
		sim.State.Coins = 0;
		var day = new DateOnly(2026, 1, 1);
		for (int i = 0; i < 8; i++) Assert.True(sim.ClaimDaily(day.AddDays(i)).Ok, $"claim day {i}");
		Assert.Equal(8 * 30 + 50, sim.State.Coins, "eight consecutive days");
		Assert.True(!sim.ClaimDaily(day.AddDays(7)).Ok, "claimed twice in a day");
		Assert.True(!sim.ClaimDaily(day.AddDays(6)).Ok, "claimed an earlier day after the clock went backwards");
		Assert.Equal(8 * 30 + 50, sim.State.Coins, "rolling back the clock must not pay coins");
		sim.ClaimDaily(day.AddDays(10));
		Assert.Equal(1, sim.State.Streak, "a missed day resets the streak");
	}

	[Spec("ECON-06")]
	public static void IncomeRepaysDebtFirst()
	{
		var sim = Adult();
		sim.State.Coins = -100;
		sim.FinishMinigame("treat_catch", 40, 40);
		Assert.Equal(-60, sim.State.Coins, "debt after income");
	}

	[Spec("ITEM-01")]
	public static void EveryItemHasAValidCategoryAndTheDataValidates()
	{
		Assert.Equal(0, Data.Validate().Count, "data errors");
		Assert.True(Data.Items.All(i => Enum.IsDefined(i.Category)), "an item has an unknown category");
		foreach (var category in new[] { ItemCategory.Food, ItemCategory.Drink, ItemCategory.Medicine, ItemCategory.Toy, ItemCategory.Furniture, ItemCategory.Clothing })
			Assert.True(Data.Items.Any(i => i.Category == category), $"no {category} items");
	}

	[Spec("ITEM-02", "ITEM-03")]
	public static void FeedingAndDrinkingApplyTheItem()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		string liked = pet.Likes[0];
		pet.Current = null;
		pet.Needs[(int)Need.Hunger] = 10;
		sim.Home.Stock[liked] = 1;
		sim.Command(CommandKind.Feed, liked);
		sim.Advance(13);
		Assert.Near(Math.Min(100, 10 + Data.Item(liked).Hunger - 9.0 * 13 / 3600), pet[Need.Hunger], 0.2, "hunger after eating");
		Assert.True(pet.Moodlets.Any(m => m.Id == "favourite_food"), "favourite food moodlet");
		Hold(pet); pet.Current = null;
		pet.Needs[(int)Need.Thirst] = 20;
		sim.Home.Stock["berry_fizz"] = 1;
		pet.Needs[(int)Need.Energy] = 50;
		float energy = pet[Need.Energy];
		sim.Command(CommandKind.Drink, "berry_fizz");
		sim.Advance(8);
		Assert.True(pet[Need.Thirst] > 50 && pet[Need.Energy] > energy, "berry fizz effects");
	}

	[Spec("ITEM-04", "ITEM-09")]
	public static void BowlsFillToCapacityAndCleaningRemovesMess()
	{
		var sim = Adult();
		sim.Home.Bowl.Clear();
		sim.Home.Stock["kibble"] = 10;
		Assert.True(sim.FillBowl().Ok && sim.Home.Bowl.Count == 3 && sim.Home.Count("kibble") == 7, "bowl fill");
		Assert.True(!sim.FillBowl().Ok, "a full bowl filled");
		sim.Home.Water = 0;
		Assert.True(sim.FillWater().Ok && sim.Home.Water == 4, "water fill");
		sim.Home.Mess = 3;
		Assert.True(sim.Clean().Ok && sim.Home.Mess == 0, "cleaning");
	}

	[Spec("ITEM-04")]
	public static void TheFoodBowlRejectsNonFood()
	{
		var sim = Adult();
		sim.Home.Bowl.Clear();
		int soap = sim.Home.Count("soap");
		Assert.True(!sim.FillBowl("soap").Ok, "soap accepted as food");
		Assert.Equal(soap, sim.Home.Count("soap"), "soap uses");
		Assert.Equal(0, sim.Home.Bowl.Count, "no food added after an invalid request");
	}

	[Spec("ITEM-05", "ITEM-06")]
	public static void FurnitureUsesSlotsAndMovingHouseStoresOverflow()
	{
		var sim = Adult();
		sim.State.Coins = 10000;
		sim.Buy("rug");
		Assert.True(!sim.Place("rug").Ok, "placed over the slot limit");
		sim.Buy("auto_feeder");
		sim.Home.Bowl.Clear(); sim.Home.Bowl.AddRange(["kibble", "kibble", "kibble"]);
		Assert.True(sim.Place("auto_feeder").Ok && sim.Home.Bowl.Count == 3 && sim.BowlCapacity == 8, "bowl swap keeps the food");
		sim.Buy("cottage");
		Assert.True(sim.MoveHouse("cottage").Ok, "move to the cottage");
		Assert.True(sim.Place("rug").Ok, "placed with free slots");
		sim.Buy("plant"); sim.Place("plant");
		sim.Buy("heater"); sim.Place("heater");
		Assert.Equal(5, sim.SlotsUsed, "slots used");
		sim.MoveHouse("cardboard_box");
		Assert.Equal(2, sim.SlotsUsed, "slots after moving back");
		Assert.True(!sim.Home.Placed.Contains("heater") && !sim.Home.Placed.Contains("plant") && !sim.Home.Placed.Contains("rug"), "newest furniture was not stored first");
		Assert.True(!sim.Remove("water_bowl").Ok, "removed the water bowl");
	}

	[Spec("ITEM-07")]
	public static void ClothingEquipsBySlotWithANewLook()
	{
		var sim = Adult();
		sim.State.Coins = 1000;
		sim.Buy("party_hat"); sim.Buy("sun_hat");
		Assert.True(sim.Equip("party_hat").Ok && sim.Pet!.Moodlets.Any(m => m.Id == "new_look"), "first equip");
		sim.Equip("sun_hat");
		Assert.Equal("sun_hat", sim.Pet!.Equipped["Head"], "one item per slot");
		sim.State.Weather = "hot";
		float covered = sim.ComfortTarget(sim.Pet);
		sim.Unequip("Head");
		Assert.True(covered > sim.ComfortTarget(sim.Pet), "a sun hat did not help in the heat");
		Assert.True(!sim.Equip("knit_sweater").Ok, "wore clothing not owned");
	}

	[Spec("ITEM-08")]
	public static void BathingNeedsSoapAndShampooCuresFleas()
	{
		var sim = Adult();
		var pet = sim.Pet!;
		pet.Current = null;
		sim.Home.Stock.Remove("soap");
		Assert.True(!sim.Command(CommandKind.Bathe, "soap").Ok, "bathed without soap");
		sim.Infect(pet, "flea_itch");
		sim.Home.Stock["flea_shampoo"] = 1;
		pet.Needs[(int)Need.Hygiene] = 10;
		Assert.True(sim.Command(CommandKind.Bathe, "flea_shampoo").Ok, "shampoo bath");
		sim.Advance(21);
		Assert.True(pet.Illness is null && pet[Need.Hygiene] >= 99, "the shampoo bath did not clean and cure");
	}
}
