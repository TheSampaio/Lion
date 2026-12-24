using System.Numerics;
using Hearthling.Sim;

namespace Hearthling;

/// <summary>A tabbed, paged list of rows shared by the shop and the inventory.</summary>
public abstract class ListScreen : Screen
{
	protected const int PageSize = 8;
	protected static readonly string[] Tabs = ["Food", "Snack", "Drink", "Medicine", "Hygiene", "Toy", "Furniture", "House", "Clothing"];
	protected int Tab;
	protected int Page;

	protected abstract List<string> Entries(string tab);
	protected abstract void Row(string id, float y);
	protected virtual string Header => "";

	public override void Build()
	{
		NavBar();
		float x = -560;
		for (int i = 0; i < Tabs.Length; i++)
		{
			int index = i;
			var tab = Ui.Button(Tabs[i], x, 250, 132, 32, () => { Tab = index; Page = 0; Refresh(); }, 0, 14);
			tab.Toggled = i == Tab;
			x += 140;
		}
		Ui.Text(Header, 0, 212, 16, Palette.Dim);
		var entries = Entries(Tabs[Tab]);
		int pages = Math.Max(1, (entries.Count + PageSize - 1) / PageSize);
		Page = Math.Clamp(Page, 0, pages - 1);
		float y = 170;
		foreach (string id in entries.Skip(Page * PageSize).Take(PageSize))
		{
			Ui.Box(0, y, 1240, 44, Palette.Panel, -5);
			Row(id, y);
			y -= 50;
		}
		if (entries.Count == 0) Ui.Text("Nothing here yet", 0, 100, 18, Palette.Dim);
		if (pages > 1)
		{
			Ui.Button("<", -100, -260, 50, 34, () => { Page--; Refresh(); }, Keys.Left, 18).Enabled = Page > 0;
			Ui.Text($"{Page + 1}/{pages}", 0, -268, 16);
			Ui.Button(">", 100, -260, 50, 34, () => { Page++; Refresh(); }, Keys.Right, 18).Enabled = Page < pages - 1;
		}
	}

	/// <summary>A short line of what an item does, from its data.</summary>
	protected string Info(string id)
	{
		if (Sim.Catalog.FindHouse(id) is { } house) return $"{house.Slots} slots  comfort {house.Comfort:0}";
		var item = Sim.Catalog.Item(id);
		var parts = new List<string>();
		void Add(string name, float value) { if (value != 0) parts.Add($"{name} {(value > 0 ? "+" : "")}{value:0}"); }
		Add("Hunger", item.Hunger); Add("Thirst", item.Thirst); Add("Energy", item.Energy); Add("Fun", item.Fun);
		Add("Social", item.Social); Add("Comfort", item.Comfort);
		if (item.Cures is { } cure) parts.Add($"cures {Sim.Catalog.Illness(cure).Name}");
		if (item.Uses > 1) parts.Add($"{item.Uses} uses");
		if (item.Durability > 0) parts.Add($"{item.Durability} plays");
		if (item.Role is FurnitureRole.Bowl or FurnitureRole.Water) parts.Add($"holds {item.Capacity}");
		if (item.Role == FurnitureRole.Bed) parts.Add($"rest {item.RestQuality:0.00}");
		if (item.Slot is { } slot) parts.Add(slot);
		if (item.Tag is { } tag) parts.Add(tag);
		if (Sim.Pet?.Likes.Contains(id) == true) parts.Add("loved");
		if (Sim.Pet?.Dislikes.Contains(id) == true) parts.Add("disliked");
		return string.Join("  ", parts);
	}

	protected string Owned(string id)
	{
		if (Sim.Catalog.FindItem(id) is { Unique: false }) return Sim.Home.Count(id) > 0 ? $"x{Sim.Home.Count(id)}" : "";
		return Sim.Home.Owned.Contains(id) ? "owned" : "";
	}
}

public sealed class ShopScreen : ListScreen
{
	public override string Name => "Shop";
	protected override string Header => Sim.State.Coins < 0 ? "You are in debt. Earn coins in Games first." : "Buy supplies. Selling returns 40 per cent.";

	protected override List<string> Entries(string tab) => tab == "House"
		? [.. Sim.Catalog.Houses.Where(h => !h.Starter).Select(h => h.Id)]
		: [.. Sim.Catalog.Items.Where(i => i.Category.ToString() == tab && !i.Starter).Select(i => i.Id)];

	protected override void Row(string id, float y)
	{
		Ui.Text(Sim.NameOf(id), -600, y - 7, 18, Palette.Ink, centered: false);
		Ui.Text(Info(id), -330, y - 6, 14, Palette.Dim, centered: false);
		Ui.Text($"{Sim.PriceOf(id)}", 250, y - 7, 18, Palette.Warn);
		Ui.Text(Owned(id), 340, y - 6, 15, Palette.Good);
		string item = id;
		Ui.Button("BUY", 450, y, 100, 34, () => App.Act(Sim.Buy(item)), 0, 15);
		Ui.Button("SELL", 565, y, 100, 34, () => App.Act(Sim.Sell(item)), 0, 15).Enabled = Owned(id).Length > 0;
	}
}

public sealed class ItemsScreen : ListScreen
{
	public override string Name => "Items";
	protected override string Header =>
		$"Bowl {Sim.Home.Bowl.Count}/{Sim.BowlCapacity}  Water {Sim.Home.Water}/{Sim.WaterCapacity}  Slots {Sim.SlotsUsed}/{Sim.SlotCount}  Home {Sim.Catalog.House(Sim.Home.House).Name}";

	protected override List<string> Entries(string tab) => tab switch
	{
		"House" => [.. Sim.Catalog.Houses.Where(h => Sim.Home.Owned.Contains(h.Id)).Select(h => h.Id)],
		_ when Enum.TryParse<ItemCategory>(tab, out var category) && category is ItemCategory.Furniture or ItemCategory.Toy or ItemCategory.Clothing =>
			[.. Sim.Catalog.Items.Where(i => i.Category == category && Sim.Home.Owned.Contains(i.Id)).Select(i => i.Id)],
		_ => [.. Sim.Catalog.Items.Where(i => i.Category.ToString() == tab && Sim.Home.Count(i.Id) > 0).Select(i => i.Id)],
	};

	protected override void Row(string id, float y)
	{
		Ui.Text(Sim.NameOf(id), -600, y - 7, 18, Palette.Ink, centered: false);
		Ui.Text(Info(id), -330, y - 6, 14, Palette.Dim, centered: false);
		Ui.Text(Owned(id), 250, y - 6, 15, Palette.Good);
		string item = id;
		var def = Sim.Catalog.FindItem(id);
		void Button(string label, float x, Func<Outcome> act) => Ui.Button(label, x, y, 110, 34, () => App.Act(act()), 0, 14);
		switch (def?.Category)
		{
			case null:
				Button(Sim.Home.House == id ? "HOME" : "MOVE IN", 450, () => Sim.MoveHouse(item));
				break;
			case ItemCategory.Food:
				Button("FEED", 450, () => Sim.Command(CommandKind.Feed, item));
				Button("TO BOWL", 570, () => Sim.FillBowl(item));
				break;
			case ItemCategory.Snack:
				Button("FEED", 450, () => Sim.Command(CommandKind.Feed, item));
				break;
			case ItemCategory.Drink:
				Button("GIVE", 450, () => Sim.Command(CommandKind.Drink, item));
				break;
			case ItemCategory.Medicine:
				Button("GIVE", 450, () => Sim.GiveMedicine(item));
				break;
			case ItemCategory.Hygiene:
				Button("BATHE", 450, () => Sim.Command(CommandKind.Bathe, item));
				break;
			case ItemCategory.Toy:
				Ui.Text($"{Sim.Home.Durability.GetValueOrDefault(id)} plays left", 340, y - 6, 14, Palette.Dim);
				Button("PLAY", 450, () => Sim.Command(CommandKind.Play, item));
				break;
			case ItemCategory.Furniture:
				bool placed = Sim.Home.Placed.Contains(id);
				Button(placed ? "STORE" : "PLACE", 450, () => placed ? Sim.Remove(item) : Sim.Place(item));
				if (placed) Ui.Text("placed", 340, y - 6, 14, Palette.Good);
				break;
			case ItemCategory.Clothing:
				bool worn = Sim.Pet?.Equipped.ContainsValue(id) == true;
				Button(worn ? "TAKE OFF" : "WEAR", 450, () => worn ? Sim.Unequip(def.Slot!) : Sim.Equip(item));
				break;
		}
	}
}

public sealed class WardrobeScreen : Screen
{
	public override string Name => "Wardrobe";
	PetView _pet = null!;

	public override void Build()
	{
		NavBar();
		Title("Wardrobe");
		var pet = Sim.Pet!;
		float y = 190;
		foreach (string slot in Simulation.ClothingSlots)
		{
			string worn = pet.Equipped.TryGetValue(slot, out var id) ? Sim.NameOf(id) : "nothing";
			Ui.Text($"{slot}: {worn}", -600, y - 7, 18, Palette.Ink, centered: false);
			string s = slot;
			Ui.Button("TAKE OFF", -200, y, 120, 34, () => App.Act(Sim.Unequip(s)), 0, 14).Enabled = pet.Equipped.ContainsKey(slot);
			y -= 50;
		}
		y -= 10;
		Ui.Text("Owned clothing", -600, y - 7, 18, Palette.Accent, centered: false);
		y -= 44;
		foreach (var item in Sim.Catalog.Items.Where(i => i.Category == ItemCategory.Clothing && Sim.Home.Owned.Contains(i.Id)).Take(6))
		{
			string id = item.Id;
			Ui.Text($"{item.Name} <{item.Slot}{(item.Tag is null ? "" : " " + item.Tag)}>", -600, y - 7, 16, Palette.Ink, centered: false);
			Ui.Button("WEAR", -200, y, 120, 32, () => App.Act(Sim.Equip(id)), 0, 14);
			y -= 42;
		}
		Ui.Text($"Weather today: {Sim.Weather.Name}{(Sim.Weather.Tag is { } tag ? $". Wear something {tag}" : "")}", 300, 200, 16, Palette.Dim);
		_pet = new PetView(App.World);
		_pet.BaseY = -60;
		_pet.TargetX = 300;
	}

	public override void Leave() => _pet?.Destroy();

	public override void Tick(float dt)
	{
		var pet = Sim.Pet!;
		_pet.Update(dt, Sim.Catalog, pet, pet.Asleep, pet.Illness is not null, pet.Stage == LifeStage.Egg ? 0 : 1.4f);
	}
}
