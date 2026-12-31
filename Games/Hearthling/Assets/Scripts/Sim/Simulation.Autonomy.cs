namespace Hearthling.Sim;

/// <summary>One activity the home currently offers the pet, with what it would refill.</summary>
public sealed record Advertisement(string Activity, string Tag, float[] Refills, string? ItemId, double Score);

public sealed partial class Simulation
{
	public const int MaxQueue = 3;
	public const float EatBelow = 70, DrinkBelow = 75, RestBelow = 80, GroomUpTo = 60;

	// ---- Activities (AUTO-10, AUTO-12) ------------------------------------------------------------

	Activity StartActivity(Pet pet, string id, bool commanded, string? itemId = null, float[]? refills = null)
	{
		var def = Catalog.Activity(id);
		var activity = new Activity
		{
			Id = def.Id, Name = def.Name, Tag = def.Tag, Duration = def.Seconds, Sleep = def.Sleep,
			Commanded = commanded, ItemId = itemId, Refills = (float[])(refills ?? def.RefillArray).Clone(),
		};
		if (def.Sleep)
		{
			activity.RestQuality = id == "nap_floor" ? B.FloorRestQuality : Catalog.Item(PlacedFor(FurnitureRole.Bed) ?? "straw_bed").RestQuality;
			activity.NightSleep = IsNight;
		}
		pet.Current = activity;
		return activity;
	}

	void ProgressActivity(Pet pet, double dt)
	{
		if (pet.Current is not { } activity) return;
		if (activity.Sleep)
		{
			if (IsNight) activity.NightSleep = true;
			float energy = pet[Need.Energy];
			if (!IsNight && (energy >= 95 || (activity.NightSleep && energy >= 60)))
			{
				pet.Current = null;
				Notify("{0} woke up.", pet.Name);
			}
			return;
		}
		double step = Math.Min(dt, activity.Duration - activity.Elapsed);
		double fraction = activity.Duration > 0 ? step / activity.Duration : 1;
		for (int i = 0; i < Needs.Count; i++)
		{
			float amount = activity.Refills[i] * (float)fraction;
			if ((Need)i == Need.Energy && amount < 0) SpendEnergy(pet, -amount);
			else pet.Needs[i] = Math.Clamp(pet.Needs[i] + amount, 0, 100);
		}
		if (activity.Weight != 0) GainWeight(pet, activity.Weight * (float)fraction);
		activity.Elapsed += step;
		if (activity.Elapsed >= activity.Duration - 1e-9)
			FinishActivity(pet, activity);
	}

	void FinishActivity(Pet pet, Activity activity)
	{
		pet.Current = null;
		if (activity.Id == "work")
		{
			State.Coins += B.WorkPay;
			Notify("{0} came home from work with {1} coins.", pet.Name, B.WorkPay);
		}
	}

	// ---- Choosing (AUTO-01..03, AUTO-09, AUTO-11) -------------------------------------------------

	void ChooseNext(Pet pet)
	{
		while (pet.Queue.Count > 0)
		{
			var command = pet.Queue[0];
			pet.Queue.RemoveAt(0);
			var result = TryStartCommand(pet, command, CommandAvailable(pet, command.Kind, command.ItemId));
			if (result.Ok) return;
			Notify("{0}", result.Message);
		}
		var offers = Advertise(pet);
		double top = offers.Max(o => o.Score);
		// Like a Sims character, the pet considers only choices close to its best one.
		var best = offers.Where(o => o.Score >= top * 0.5).OrderByDescending(o => o.Score).Take(3).ToList();
		int index = _rng.Weighted(best.Select(o => o.Score).ToList());
		var choice = best[index < 0 ? 0 : index];
		StartAutonomous(pet, choice);
	}

	static float Urgency(float need) => (100 - need) / 100 * ((100 - need) / 100);

	/// <summary>Scores every activity the home offers right now (AUTO-02, AUTO-03).</summary>
	public List<Advertisement> Advertise(Pet pet)
	{
		var offers = new List<Advertisement>();
		void Offer(string id, float[]? refills = null, string? itemId = null)
		{
			var def = Catalog.Activity(id);
			var advertised = refills ?? def.AdvertiseArray;
			refills ??= def.RefillArray;
			double score = 0;
			for (int i = 0; i < Needs.Count; i++)
				if (advertised[i] > 0) score += Urgency(pet.Needs[i]) * advertised[i] / 100;
			foreach (string trait in pet.Traits)
				score *= Catalog.Trait(trait).Prefer.GetValueOrDefault(def.Tag, 1);
			if (def.Tag == "rest" && IsNight) score *= 3;
			score += _rng.NextDouble() * 0.05;
			offers.Add(new Advertisement(id, def.Tag, refills, itemId, score));
		}

		// Thresholds keep the pet from emptying its bowls or napping while it has no need to.
		if (Home.Bowl.Count > 0 && pet[Need.Hunger] < EatBelow) Offer("eat", FoodRefills(Catalog.Item(Home.Bowl[0])), Home.Bowl[0]);
		if (Home.Water > 0 && pet[Need.Thirst] < DrinkBelow) Offer("drink");
		if (pet[Need.Energy] < RestBelow || IsNight)
		{
			if (PlacedFor(FurnitureRole.Bed) is { } bed) Offer("sleep", Scaled(Catalog.Activity("sleep").RefillArray, Catalog.Item(bed).RestQuality));
			Offer("nap_floor");
		}
		if (pet.Illness is null || !Catalog.Illness(pet.Illness.Id).BlocksPlay)
			foreach (string toy in OwnedToys())
				Offer("play_toy", ToyRefills(pet, "play_toy", toy), toy);
		if (PlacedFor(FurnitureRole.Litter) is not null) Offer("relief");
		// Grooming only tidies; a full clean still needs the player's bath.
		if (pet.Has("neat") && pet[Need.Hygiene] < GroomUpTo)
		{
			var groom = (float[])Catalog.Activity("groom").RefillArray.Clone();
			groom[(int)Need.Hygiene] = Math.Min(groom[(int)Need.Hygiene], GroomUpTo - pet[Need.Hygiene]);
			Offer("groom", groom);
		}
		if (pet.Has("glutton") && pet[Need.Hunger] < 60 && FirstInStock(ItemCategory.Snack) is { } snack)
			Offer("raid_snacks", FoodRefills(Catalog.Item(snack)), snack);
		Offer("wander");
		Offer("idle");
		Offer("seek_attention");
		return offers;
	}

	static float[] Scaled(float[] values, float scale) => values.Select(v => v * scale).ToArray();

	float[] FoodRefills(ItemDef item)
	{
		var refills = new float[Needs.Count];
		refills[(int)Need.Hunger] = item.Hunger;
		refills[(int)Need.Thirst] = item.Thirst;
		refills[(int)Need.Energy] = item.Energy;
		refills[(int)Need.Fun] = item.Fun;
		refills[(int)Need.Social] = item.Social;
		refills[(int)Need.Comfort] = item.Comfort;
		return refills;
	}

	float[] ToyRefills(Pet pet, string activity, string? toy)
	{
		var refills = (float[])Catalog.Activity(activity).RefillArray.Clone();
		float gain = pet.Traits.Aggregate(1f, (m, t) => m * Catalog.Trait(t).FunGain);
		float toyFun = toy is null ? 10 : Catalog.Item(toy).Fun;
		refills[(int)Need.Fun] = (refills[(int)Need.Fun] + toyFun) * gain;
		if (toy is not null)
		{
			refills[(int)Need.Social] += Catalog.Item(toy).Social;
			refills[(int)Need.Energy] += Catalog.Item(toy).Energy;
		}
		return refills;
	}

	IEnumerable<string> OwnedToys() => Home.Owned.Where(id => Catalog.FindItem(id)?.Category == ItemCategory.Toy && Home.Durability.GetValueOrDefault(id) > 0).OrderBy(id => id);

	void StartAutonomous(Pet pet, Advertisement offer)
	{
		switch (offer.Activity)
		{
			case "eat":
				Home.Bowl.RemoveAt(0);
				BeginEating(pet, "eat", Catalog.Item(offer.ItemId!), commanded: false);
				return;
			case "raid_snacks":
				TakeUnit(offer.ItemId!);
				BeginEating(pet, "raid_snacks", Catalog.Item(offer.ItemId!), commanded: false);
				Notify("{0} raided the snack cupboard.", pet.Name);
				return;
			case "drink":
				Home.Water--;
				State.Stats.Drinks++;
				break;
			case "play_toy":
				WearToy(offer.ItemId!);
				break;
		}
		StartActivity(pet, offer.Activity, commanded: false, offer.ItemId, offer.Refills);
		if (offer.Activity == "play_toy") MaybeSprain(pet);
	}

	void BeginEating(Pet pet, string activity, ItemDef food, bool commanded)
	{
		var started = StartActivity(pet, activity, commanded, food.Id, FoodRefills(food));
		started.Weight = food.Weight;
		State.Stats.Meals++;
		if (pet.Likes.Contains(food.Id))
		{
			float scale = pet.Traits.Aggregate(1f, (m, t) => m * Catalog.Trait(t).LikedMoodScale);
			AddMoodlet(pet, "favourite_food", "Favourite food", 12 * scale, 3);
		}
		else if (pet.Dislikes.Contains(food.Id))
			AddMoodlet(pet, "yuck", "Yuck", -6, 2);
	}

	void WearToy(string toy)
	{
		int left = Home.Durability.GetValueOrDefault(toy) - 1;
		Home.Durability[toy] = left;
		if (left > 0) return;
		Home.Owned.Remove(toy);
		Home.Durability.Remove(toy);
		State.Stats.ToysBroken++;
		Notify("The {0} broke.", Catalog.Item(toy).Name);
	}

	void MaybeSprain(Pet pet)
	{
		if (pet[Need.Energy] < 15 && pet.Illness is null && _rng.Chance(0.4))
		{
			Infect(pet, "sprain", 20);
			Notify("{0} hurt itself playing while exhausted.", pet.Name);
		}
	}

	// ---- Signals (AUTO-05) ------------------------------------------------------------------------

	public List<string> Signals()
	{
		var signals = new List<string>();
		if (Pet is not { Dead: false } pet || pet.Stage == LifeStage.Egg) return signals;
		if (pet.Collapsed) signals.Add("Collapse");
		if (pet.Illness is not null) signals.Add("Unwell");
		if (pet[Need.Hunger] < 40 && Home.Bowl.Count == 0) signals.Add("FoodBowlEmpty");
		if (pet[Need.Thirst] < 40 && Home.Water == 0) signals.Add("WaterBowlEmpty");
		if (pet[Need.Hygiene] < 25) signals.Add("Dirty");
		if (Home.Mess > 0) signals.Add("Mess");
		if (pet[Need.Social] < 25) signals.Add("Lonely");
		if (pet[Need.Fun] < 25 && !OwnedToys().Any()) signals.Add("Bored");
		return signals;
	}

	public static string SignalText(string signal) => signal switch
	{
		"Collapse" => "Collapsed! Emergency care needed",
		"Unwell" => "Looks unwell. Visit the vet",
		"FoodBowlEmpty" => "Begging at an empty bowl",
		"WaterBowlEmpty" => "The water bowl is empty",
		"Dirty" => "Needs a bath",
		"Mess" => "The house needs cleaning",
		"Lonely" => "Wants your attention",
		"Bored" => "Bored. A toy would help",
		_ => signal,
	};

	// ---- Commands (AUTO-09, AUTO-13) --------------------------------------------------------------

	public Outcome Command(CommandKind kind, string? itemId = null)
	{
		if (LivingPet() is not { } pet) return NoPet();
		if (pet.Away) return Outcome.Fail($"{pet.Name} is at work.");
		if (pet.Asleep) return Outcome.Fail($"{pet.Name} is asleep. Wake it first.");
		if (pet.Queue.Count >= MaxQueue) return Outcome.Fail("Wait for the queued actions first.");
		var check = CommandAvailable(pet, kind, itemId);
		if (!check.Ok) return check;
		var command = new Command { Kind = kind, ItemId = itemId };
		// A command interrupts autonomous activity; what was already gained stays gained.
		if (pet.Current is { Commanded: false, Sleep: false }) pet.Current = null;
		if (pet.Current is null && pet.Queue.Count == 0)
		{
			var result = TryStartCommand(pet, command, check);
			if (!result.Ok)
			{
				ChooseNext(pet);
				Notify("{0}", result.Message);
			}
			State.RngState = _rng.State;
			return result;
		}
		pet.Queue.Add(command);
		if (pet.Current is null) ChooseNext(pet);
		State.RngState = _rng.State;
		return Outcome.Done(check.Message);
	}

	Outcome CommandAvailable(Pet pet, CommandKind kind, string? itemId)
	{
		ItemDef? item = itemId is null ? null : Catalog.FindItem(itemId);
		return kind switch
		{
			CommandKind.Feed when item is not { Category: ItemCategory.Food or ItemCategory.Snack } => Outcome.Fail("Choose a food."),
			CommandKind.Drink when item is not { Category: ItemCategory.Drink } => Outcome.Fail("Choose a drink."),
			CommandKind.Bathe when item is not { Category: ItemCategory.Hygiene } => Outcome.Fail("A bath needs soap or shampoo."),
			CommandKind.Play when itemId is not null && item is not { Category: ItemCategory.Toy } => Outcome.Fail("That is not a toy."),
			CommandKind.Play when item is not null && !Home.Owned.Contains(item.Id) => Outcome.Fail($"You do not own a {item.Name}."),
			CommandKind.Feed or CommandKind.Drink or CommandKind.Bathe when Home.Count(itemId!) <= 0 => Outcome.Fail($"You have no {item!.Name}."),
			_ => Outcome.Done(kind switch
			{
				CommandKind.Feed => $"Offering {item!.Name}.",
				CommandKind.Drink => $"Offering {item!.Name}.",
				CommandKind.Bathe => "Running a bath.",
				CommandKind.Play => "Let's play!",
				_ => $"Petting {pet.Name}.",
			}),
		};
	}

	/// <summary>The chance and reason a pet turns a command down, before the roll.</summary>
	public (double Chance, string Reason) RefusalOdds(Pet pet, Command command)
	{
		float mood = Mood(pet);
		double chance = mood >= 60 ? 0 : (60 - mood) / 60 * 0.5;
		string reason = $"{pet.Name} is not in the mood.";
		string key = command.Kind.ToString().ToLowerInvariant();
		foreach (string id in pet.Traits)
		{
			var trait = Catalog.Trait(id);
			if (!trait.Refuse.TryGetValue(key, out float extra)) continue;
			if (id == "lazy" && pet[Need.Energy] >= 50) continue;
			chance += extra;
			reason = $"{pet.Name} is being {trait.Name.ToLowerInvariant()}.";
		}
		if (command.Kind == CommandKind.Play)
		{
			if (pet.Illness is { } illness && Catalog.Illness(illness.Id).BlocksPlay) return (1, $"{pet.Name} is hurt and cannot play.");
			if (pet[Need.Energy] < 15) return (1, $"{pet.Name} is too tired to play.");
		}
		if (command.Kind == CommandKind.Feed && pet.Has("picky") && pet.Dislikes.Contains(command.ItemId!))
			return (1, $"{pet.Name} refuses to eat that.");
		return (Math.Min(1, chance), reason);
	}

	Outcome TryStartCommand(Pet pet, Command command, Outcome check)
	{
		if (!check.Ok) return check;
		var (chance, reason) = RefusalOdds(pet, command);
		if (_rng.Chance(chance))
		{
			State.Stats.Refusals++;
			return Outcome.Fail(reason);
		}
		var item = command.ItemId is null ? null : Catalog.Item(command.ItemId);
		switch (command.Kind)
		{
			case CommandKind.Feed:
				TakeUnit(item!.Id);
				BeginEating(pet, "feed", item, commanded: true);
				break;
			case CommandKind.Drink:
				TakeUnit(item!.Id);
				State.Stats.Drinks++;
				StartActivity(pet, "give_drink", true, item.Id, FoodRefills(item));
				break;
			case CommandKind.Pet:
				StartActivity(pet, "pet", true);
				break;
			case CommandKind.Play:
				if (item is not null) WearToy(item.Id);
				StartActivity(pet, "play_together", true, item?.Id, ToyRefills(pet, "play_together", item?.Id));
				MaybeSprain(pet);
				break;
			case CommandKind.Bathe:
				TakeUnit(item!.Id);
				StartActivity(pet, "bathe", true, item.Id);
				if (item.Cures is { } cure && pet.Illness?.Id == cure)
				{
					pet.Illness = null;
					Notify("The {0} got rid of the fleas.", item.Name);
				}
				break;
		}
		return check;
	}

	/// <summary>Puts the pet to bed, or on the floor without a bed.</summary>
	public Outcome Sleep()
	{
		if (LivingPet() is not { } pet) return NoPet();
		if (pet.Away) return Outcome.Fail($"{pet.Name} is at work.");
		if (pet.Asleep) return Outcome.Fail($"{pet.Name} is already asleep.");
		pet.Queue.Clear();
		StartActivity(pet, PlacedFor(FurnitureRole.Bed) is null ? "nap_floor" : "sleep", commanded: true);
		if (IsReadyToPass(pet)) Die(pet, DeathCause.OldAge);
		return Outcome.Done($"{pet.Name} curls up to sleep.");
	}

	public Outcome Wake()
	{
		if (LivingPet() is not { } pet) return NoPet();
		if (!pet.Asleep) return Outcome.Fail($"{pet.Name} is awake.");
		pet.Current = null;
		if (pet[Need.Energy] < 60) AddMoodlet(pet, "groggy", "Groggy", -5, 2);
		return Outcome.Done($"{pet.Name} is awake.");
	}
}
