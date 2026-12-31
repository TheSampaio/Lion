using System.Globalization;

namespace Hearthling.Sim;

public sealed partial class Simulation
{
	public static readonly string[] ClothingSlots = ["Head", "Face", "Neck", "Body"];

	// ---- Wallet (ECON-01..06) ---------------------------------------------------------------------

	bool Spend(int coins)
	{
		if (State.Coins < coins) return false;
		State.Coins -= coins;
		return true;
	}

	public int PriceOf(string id) => Catalog.FindHouse(id)?.Price ?? Catalog.FindItem(id)?.Price ?? 0;
	public string NameOf(string id) => Catalog.FindHouse(id)?.Name ?? Catalog.FindItem(id)?.Name ?? id;

	public Outcome Buy(string id)
	{
		if (State.Coins < 0) return Outcome.Fail("Pay off your debt before shopping.");
		var house = Catalog.FindHouse(id);
		var item = Catalog.FindItem(id);
		if (house is null && item is null) return Outcome.Fail("That is not for sale.");
		bool unique = house is not null || item!.Unique;
		if (unique && Home.Owned.Contains(id)) return Outcome.Fail($"You already own the {NameOf(id)}.");
		int price = PriceOf(id);
		if (!Spend(price)) return Outcome.Fail($"The {NameOf(id)} costs {price} coins. You have {State.Coins}.");
		if (unique)
		{
			Home.Owned.Add(id);
			if (item is { Category: ItemCategory.Toy }) Home.Durability[id] = item.Durability;
		}
		else
			Home.Stock[id] = Home.Count(id) + item!.Uses;
		Notify("Bought {0} for {1} coins.", NameOf(id), price);
		return Outcome.Done($"Bought {NameOf(id)}.");
	}

	public Outcome Sell(string id)
	{
		var item = Catalog.FindItem(id);
		var house = Catalog.FindHouse(id);
		if (item is null && house is null) return Outcome.Fail("That cannot be sold.");
		if (item is { Starter: true } || house is { Starter: true }) return Outcome.Fail("Starter items cannot be sold.");
		if (Home.Placed.Contains(id)) return Outcome.Fail("Remove it from the house first.");
		if (Home.House == id) return Outcome.Fail("You cannot sell the house you live in.");
		if (Pet?.Equipped.ContainsValue(id) == true) return Outcome.Fail("Take it off first.");
		if (house is not null || item!.Unique)
		{
			if (!Home.Owned.Remove(id)) return Outcome.Fail("You do not own that.");
			Home.Durability.Remove(id);
		}
		else if (!TakeUnit(id)) return Outcome.Fail("You have none to sell.");
		int unitsPerPurchase = item is { Unique: false } ? item.Uses : 1;
		int value = (int)Math.Floor(PriceOf(id) * B.SellRatio / unitsPerPurchase);
		State.Coins += value;
		return Outcome.Done($"Sold {NameOf(id)} for {value} coins.");
	}

	/// <summary>Pays the allowance on the first session of a local calendar day (ECON-04).</summary>
	public Outcome ClaimDaily(DateOnly today)
	{
		bool hasPrevious = DateOnly.TryParseExact(State.LastDaily, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var previous);
		if (hasPrevious && today <= previous) return Outcome.Fail("Already claimed for this date.");
		bool consecutive = hasPrevious && today.DayNumber - previous.DayNumber == 1;
		State.Streak = consecutive ? State.Streak + 1 : 1;
		State.LastDaily = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		int paid = B.DailyAllowance;
		if (State.Streak >= B.StreakDays)
		{
			paid += B.StreakBonus;
			State.Streak = 0;
		}
		State.Coins += paid;
		Notify("Daily allowance: {0} coins.", paid);
		return Outcome.Done($"+{paid} coins.");
	}

	public Outcome CanWork()
	{
		if (LivingPet() is not { } pet) return NoPet();
		if (pet.Collapsed) return Outcome.Fail($"{pet.Name} needs emergency care.");
		if (pet.Stage < LifeStage.Adult) return Outcome.Fail("Only adults can work.");
		if (pet.Away) return Outcome.Fail($"{pet.Name} is already at work.");
		if (pet.Illness is not null) return Outcome.Fail($"{pet.Name} is too ill to work.");
		if (pet.Asleep) return Outcome.Fail($"{pet.Name} is asleep.");
		if (pet[Need.Energy] < B.WorkMinEnergy) return Outcome.Fail($"{pet.Name} is too tired to work.");
		if (pet.WorkedDay == DayIndex) return Outcome.Fail($"{pet.Name} already worked today.");
		return Outcome.Done("");
	}

	public Outcome StartWork()
	{
		var check = CanWork();
		if (!check.Ok) return check;
		var pet = Pet!;
		pet.Queue.Clear();
		pet.WorkedDay = DayIndex;
		var activity = StartActivity(pet, "work", commanded: true);
		activity.Duration = B.WorkHours * Hour;
		Notify("{0} left for a shift at work.", pet.Name);
		return Outcome.Done($"{pet.Name} will be back in {B.WorkHours:0} hours.");
	}

	// ---- Minigames (GAME-01, GAME-02) -------------------------------------------------------------

	public Outcome CanPlayMinigame()
	{
		if (LivingPet() is not { } pet) return NoPet();
		if (pet.Collapsed) return Outcome.Fail($"{pet.Name} needs emergency care.");
		if (pet.Stage < LifeStage.Child) return Outcome.Fail($"{pet.Name} is too young for games.");
		if (pet.Away) return Outcome.Fail($"{pet.Name} is at work.");
		if (pet.Asleep) return Outcome.Fail($"{pet.Name} is asleep.");
		if (pet.Illness is { } illness && Catalog.Illness(illness.Id).BlocksPlay) return Outcome.Fail($"{pet.Name} is hurt.");
		if (pet[Need.Energy] < B.MinigameMinEnergy) return Outcome.Fail($"{pet.Name} is too tired to play.");
		return Outcome.Done("");
	}

	public Outcome FinishMinigame(string game, int coins, int score)
	{
		if (LivingPet() is not { } pet) return NoPet();
		State.Coins += Math.Max(0, coins);
		pet[Need.Fun] += B.MinigameFun;
		pet[Need.Social] += B.MinigameSocial;
		SpendEnergy(pet, B.MinigameEnergyCost);
		bool record = score > State.Best.GetValueOrDefault(game);
		if (record) State.Best[game] = score;
		Notify("{0} earned {1} coins playing.", pet.Name, coins);
		return Outcome.Done(record ? $"New best! +{coins} coins." : $"+{coins} coins.");
	}

	// ---- Stock -------------------------------------------------------------------------------------

	bool TakeUnit(string id)
	{
		int count = Home.Count(id);
		if (count <= 0) return false;
		if (count == 1) Home.Stock.Remove(id);
		else Home.Stock[id] = count - 1;
		return true;
	}

	string? FirstInStock(ItemCategory category) =>
		Home.Stock.Keys.Where(id => Catalog.Item(id).Category == category).OrderBy(id => id).FirstOrDefault();

	public IEnumerable<(ItemDef Item, int Count)> Inventory(ItemCategory category) =>
		Catalog.Items.Where(i => i.Category == category && Home.Count(i.Id) > 0).Select(i => (i, Home.Count(i.Id)));

	// ---- Household (ITEM-04..09) ------------------------------------------------------------------

	public string? PlacedFor(FurnitureRole role) => Home.Placed.FirstOrDefault(id => Catalog.Item(id).Role == role);

	public int SlotsUsed => Home.Placed.Count(id => Catalog.Item(id).UsesSlot);
	public int SlotCount => Catalog.House(Home.House).Slots;
	public int BowlCapacity => PlacedFor(FurnitureRole.Bowl) is { } bowl ? Catalog.Item(bowl).Capacity : 0;
	public int WaterCapacity => PlacedFor(FurnitureRole.Water) is { } water ? Catalog.Item(water).Capacity : 0;

	/// <summary>Moves food into the bowl, preferring the given food, then foods the pet likes.</summary>
	public Outcome FillBowl(string? foodId = null)
	{
		if (foodId is not null && Catalog.FindItem(foodId) is not { Category: ItemCategory.Food })
			return Outcome.Fail("Choose a food for the bowl.");
		if (BowlCapacity == 0) return Outcome.Fail("Place a bowl first.");
		int added = 0;
		while (Home.Bowl.Count < BowlCapacity)
		{
			string? food = foodId is not null && Home.Count(foodId) > 0 ? foodId : BowlFoodChoice();
			if (food is null) break;
			TakeUnit(food);
			Home.Bowl.Add(food);
			added++;
		}
		if (added == 0) return Outcome.Fail(Home.Bowl.Count >= BowlCapacity ? "The bowl is already full." : "You have no food. Visit the shop.");
		return Outcome.Done($"Added {added} meal{(added == 1 ? "" : "s")} to the bowl.");
	}

	string? BowlFoodChoice()
	{
		var foods = Catalog.Items.Where(i => i.Category == ItemCategory.Food && Home.Count(i.Id) > 0).Select(i => i.Id).ToList();
		return foods.FirstOrDefault(f => Pet?.Likes.Contains(f) == true) ?? foods.FirstOrDefault(f => Pet?.Dislikes.Contains(f) != true) ?? foods.FirstOrDefault();
	}

	public Outcome FillWater()
	{
		if (WaterCapacity == 0) return Outcome.Fail("Place a water bowl first.");
		if (Home.Water >= WaterCapacity) return Outcome.Fail("The water bowl is full.");
		Home.Water = WaterCapacity;
		return Outcome.Done("Fresh water poured.");
	}

	public Outcome Clean()
	{
		if (Home.Mess == 0) return Outcome.Fail("The house is already clean.");
		Home.Mess = 0;
		return Outcome.Done("All clean.");
	}

	public Outcome Place(string id)
	{
		if (Catalog.FindItem(id) is not { Category: ItemCategory.Furniture } item) return Outcome.Fail("That is not furniture.");
		if (!Home.Owned.Contains(id)) return Outcome.Fail($"You do not own a {item.Name}.");
		if (Home.Placed.Contains(id)) return Outcome.Fail($"The {item.Name} is already placed.");
		string? replaced = item.Role is FurnitureRole.Bed or FurnitureRole.Bowl or FurnitureRole.Water or FurnitureRole.Litter ? PlacedFor(item.Role) : null;
		if (replaced is null && item.UsesSlot && SlotsUsed >= SlotCount)
			return Outcome.Fail($"No free slot. The {Catalog.House(Home.House).Name} has {SlotCount}.");
		if (replaced is not null) Home.Placed.Remove(replaced);
		Home.Placed.Add(id);
		if (item.Role == FurnitureRole.Bowl) ReturnOverflowFood();
		if (item.Role == FurnitureRole.Water) Home.Water = Math.Min(Home.Water, item.Capacity);
		return Outcome.Done(replaced is null ? $"Placed the {item.Name}." : $"Swapped in the {item.Name}.");
	}

	public Outcome Remove(string id)
	{
		if (!Home.Placed.Contains(id)) return Outcome.Fail("That is not placed.");
		var item = Catalog.Item(id);
		if (item.Role is FurnitureRole.Water or FurnitureRole.Litter) return Outcome.Fail($"The home always needs a {item.Role.ToString().ToLowerInvariant()}. Swap it instead.");
		Home.Placed.Remove(id);
		if (item.Role == FurnitureRole.Bowl) ReturnOverflowFood();
		return Outcome.Done($"Stored the {item.Name}.");
	}

	void ReturnOverflowFood()
	{
		while (Home.Bowl.Count > BowlCapacity)
		{
			string food = Home.Bowl[^1];
			Home.Bowl.RemoveAt(Home.Bowl.Count - 1);
			Home.Stock[food] = Home.Count(food) + 1;
		}
	}

	public Outcome MoveHouse(string id)
	{
		if (Catalog.FindHouse(id) is not { } house) return Outcome.Fail("Unknown house.");
		if (!Home.Owned.Contains(id)) return Outcome.Fail($"Buy the {house.Name} first.");
		if (Home.House == id) return Outcome.Fail("You already live there.");
		Home.House = id;
		int stored = 0;
		while (SlotsUsed > house.Slots)
		{
			string newest = Home.Placed.Last(p => Catalog.Item(p).UsesSlot);
			Home.Placed.Remove(newest);
			stored++;
		}
		ReturnOverflowFood();
		Notify("Moved into the {0}.", house.Name);
		return Outcome.Done(stored > 0 ? $"Moved. {stored} item{(stored == 1 ? "" : "s")} went to storage." : $"Welcome to the {house.Name}!");
	}

	// ---- Wardrobe (ITEM-07) -----------------------------------------------------------------------

	public Outcome Equip(string id)
	{
		if (LivingPet() is not { } pet) return NoPet();
		if (Catalog.FindItem(id) is not { Category: ItemCategory.Clothing, Slot: { } slot } item) return Outcome.Fail("That cannot be worn.");
		if (!Home.Owned.Contains(id)) return Outcome.Fail($"You do not own the {item.Name}.");
		pet.Equipped[slot] = id;
		if (pet.WornBefore.Add(id)) AddMoodlet(pet, "new_look", "New look", 6, 6);
		return Outcome.Done($"{pet.Name} is wearing the {item.Name}.");
	}

	public Outcome Unequip(string slot)
	{
		if (LivingPet() is not { } pet) return NoPet();
		return pet.Equipped.Remove(slot) ? Outcome.Done("Taken off.") : Outcome.Fail("Nothing is worn there.");
	}
}
