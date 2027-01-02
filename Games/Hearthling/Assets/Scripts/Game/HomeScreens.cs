using System.Numerics;
using Hearthling.Sim;
using Lion.Engine;

namespace Hearthling;

public sealed class HomeScreen : Screen
{
	public override string Name => "Home";
	const float BedX = -520, BowlX = -385, WaterX = -255, LitterX = 230, ToyX = 60, FloorY = -215;
	static readonly Icon[] NeedIcons =
	[
		Icon.Hunger, Icon.Thirst, Icon.Energy, Icon.Hygiene, Icon.Bladder, Icon.Fun, Icon.Social, Icon.Comfort
	];

	PetView? _pet;
	Label _identity = null!, _status = null!, _activity = null!, _signal = null!, _supplies = null!, _mess = null!, _health = null!;
	readonly List<(Need Need, Bar Bar)> _needs = [];
	readonly Entity[] _messMarks = new Entity[4];
	Bar _mood = null!, _healthBar = null!;
	UiButton _sleep = null!;
	float _wanderTimer;
	int _shownMess = -1;
	string _lastActivity = "";

	public override void Build()
	{
		_needs.Clear();
		_shownMess = -1;
		NavBar();
		Ui.Panel(-161, -2, 918, 520, -23);
		Ui.Image(Art.Scene(Art.House(Sim.Home.House)), -161, 4, 905, 496, -20);
		Ui.Panel(465, 103, 320, 310, -20);
		Ui.Panel(465, -153, 320, 190, -20);
		Header("Needs & mood", Glyph.Heart, 235);
		Header("Care summary", Glyph.Book, -87);
		Ui.Panel(-477, 226, 228, 33, -15, inset: true);
		Ui.Image(Art.Symbol(Glyph.Home), -569, 226, 20, 20, 20, Palette.Accent);
		Ui.Text(Sim.Catalog.House(Sim.Home.House).Name, -549, 226, 19, centered: false, font: Ui.Bold);

		Furniture(FurnitureRole.Bed, BedX, -200, 140, 44);
		Furniture(FurnitureRole.Bowl, BowlX, -215, 64, 26);
		Furniture(FurnitureRole.Water, WaterX, -215, 64, 26);
		Furniture(FurnitureRole.Litter, LitterX, -205, 120, 36);
		float decorX = -470;
		foreach (string id in Sim.Home.Placed.Where(id => Sim.Catalog.Item(id).Role == FurnitureRole.Decor))
		{
			Ui.Image(Art.Hud(Icon.Comfort), decorX, 40, 90, 90, -15, PetView.ItemColor(id));
			Ui.Text(Sim.NameOf(id), decorX, -16, 13, Palette.Dim);
			decorX += 130;
		}
		for (int i = 0; i < _messMarks.Length; i++)
			_messMarks[i] = Ui.Image(Art.Hud(Icon.Pebble), 110 + i * 32, -233, 24, 13, -10, new(0.70f, 0.51f, 0.34f)).Entity;

		_identity = Ui.Text("", -152, 196, 33, Palette.Ink, font: Ui.Display);
		_status = Ui.Text("", -152, 167, 19, Palette.Dim);
		_activity = Ui.Text("", -152, 139, 20, Palette.Ink, font: Ui.Bold);
		_signal = Ui.Text("", -152, 113, 18, Palette.Warn);

		float y = 203;
		foreach (Need need in Enum.GetValues<Need>())
		{
			_needs.Add((need, Ui.Bar(need.ToString(), 323, y, 286, 12, 111, NeedIcons[(int)need], showValue: true)));
			y -= 24;
		}
		Ui.Box(466, 21, 282, 1, new(0.47f, 0.30f, 0.42f), 3);
		y -= 5;
		_mood = Ui.Bar("Mood", 323, y, 286, 12, 111, Icon.Mood, showValue: true);
		_healthBar = Ui.Bar("Health", 323, y - 24, 286, 12, 111, Icon.Health, showValue: true);
		_health = CareLine(Icon.Health, -125);
		_supplies = CareLine(Icon.Thirst, -159);
		_mess = CareLine(Icon.Bladder, -193);

		float x = -560;
		UiButton Action(string label, char key, AtlasCell icon, Action click, Vector3? tint = null)
		{
			var button = Ui.IconButton(label, icon, x, -298, 132, 65, click, Keys.Letter(key), key.ToString(), stacked: true, tint: tint);
			x += 140;
			return button;
		}
		Action("Feed", 'F', Art.Furniture(1), () => Pick("Feed", [ItemCategory.Food, ItemCategory.Snack], id => App.Act(Sim.Command(CommandKind.Feed, id))));
		Action("Drink", 'D', Art.Hud(Icon.Thirst), () => Pick("Drink", [ItemCategory.Drink], id => App.Act(Sim.Command(CommandKind.Drink, id))));
		Action("Pet", 'P', Art.Symbol(Glyph.Hand), () => App.Act(Sim.Command(CommandKind.Pet)), Palette.Accent);
		Action("Play", 'G', Art.Hud(Icon.Fun), PickToy);
		Action("Bathe", 'B', Art.Hud(Icon.Hygiene), () => Pick("Bathe with", [ItemCategory.Hygiene], id => App.Act(Sim.Command(CommandKind.Bathe, id))));
		Action("Clean", 'C', Art.Symbol(Glyph.Broom), () => App.Act(Sim.Clean()), Palette.Accent);
		_sleep = Action("Sleep", 'S', Art.Symbol(Glyph.Moon), () => App.Act(Sim.Pet!.Asleep ? Sim.Wake() : Sim.Sleep()), new(0.90f, 0.78f, 1));
		Action("Meds", 'M', Art.Symbol(Glyph.Meds), () => Pick("Give medicine", [ItemCategory.Medicine], id => App.Act(Sim.GiveMedicine(id))), new(1, 0.70f, 0.71f));
		Action("Fill bowls", 'W', Art.Symbol(Glyph.WateringCan), FillBowls, new(0.64f, 0.87f, 0.95f));

		_pet ??= new PetView(App.World) { BaseY = FloorY, TargetX = -160, PresentationScale = 1.15f };
		if (App.Away is { } away) ShowAway(away);
	}

	void Header(string title, Glyph glyph, float y)
	{
		Ui.Image(Art.Symbol(glyph), 338, y, 22, 22, 20, Palette.Accent);
		Ui.Text(title, 359, y, 22, Palette.Accent, centered: false, font: Ui.Display);
		Ui.Box(466, y - 16, 282, 1, new(0.47f, 0.30f, 0.42f), 3);
	}

	Label CareLine(Icon icon, float y)
	{
		Ui.Image(Art.Hud(icon), 338, y, 23, 23, 20);
		return Ui.Text("", 360, y, 18, Palette.Ink, centered: false);
	}

	void Furniture(FurnitureRole role, float x, float y, float w, float h)
	{
		if (Sim.PlacedFor(role) is not { } id) return;
		Ui.Image(Art.Furniture((int)role - (int)FurnitureRole.Bed), x, y, w, h, -12);
		Ui.Text(Sim.NameOf(id), x, -253, 15, Palette.Ink);
	}

	void FillBowls()
	{
		var food = Sim.FillBowl();
		var water = Sim.FillWater();
		App.Act(food.Ok || water.Ok ? Outcome.Done($"{(food.Ok ? food.Message : "")} {(water.Ok ? water.Message : "")}".Trim()) : Outcome.Fail(food.Message));
	}

	void PickToy()
	{
		var toys = Sim.Home.Owned.Where(id => Sim.Catalog.FindItem(id)?.Category == ItemCategory.Toy).OrderBy(id => id)
			.Select(id => (id, $"{Sim.NameOf(id)} <{Sim.Home.Durability.GetValueOrDefault(id)}>")).ToList();
		toys.Insert(0, ("", "Bare hands"));
		Overlay("Play with", toys, id => App.Act(Sim.Command(CommandKind.Play, id.Length == 0 ? null : id)));
	}

	void Pick(string title, ItemCategory[] categories, Action<string> use)
	{
		var options = categories.SelectMany(c => Sim.Inventory(c)).Select(e => (e.Item.Id, $"{e.Item.Name} x{e.Count}")).ToList();
		if (options.Count == 0) { App.ShowToast($"Nothing to {title.ToLowerInvariant()}. Visit the shop.", false); return; }
		Overlay(title, options, use);
	}

	void Overlay(string title, List<(string Id, string Label)> options, Action<string> use)
	{
		var ui = App.OverlayUi;
		ui.Clear();
		int rows = Math.Min(options.Count, 10);
		float height = 110 + rows * 44;
		ui.Panel(-150, 0, 420, height, 0);
		ui.Text(title, -150, height / 2 - 40, 30, Palette.Accent, font: Ui.Display);
		float y = height / 2 - 80;
		foreach (var (id, label) in options.Take(rows))
		{
			string chosen = id;
			ui.Button(label, -150, y, 360, 36, () => { ui.Clear(); use(chosen); }, 0, 15);
			y -= 44;
		}
		ui.Button("CANCEL ESC", -150, -height / 2 + 30, 200, 32, ui.Clear, Keys.Escape, 14);
	}

	void ShowAway(AwaySummary away)
	{
		var ui = App.OverlayUi;
		ui.Clear();
		ui.Panel(-150, 20, 560, 300, 0);
		ui.Text("While you were away", -150, 140, 30, Palette.Accent, font: Ui.Display);
		var time = TimeSpan.FromSeconds(away.Seconds);
		ui.Text($"{(int)time.TotalHours} h {time.Minutes} min passed", -150, 100, 18);
		ui.Text($"Meals {away.Meals}  Drinks {away.Drinks}  Accidents {away.Accidents}", -150, 64, 18);
		ui.Text($"Illnesses {away.Illnesses}  Toys broken {away.ToysBroken}", -150, 34, 18);
		string alerts = away.Signals.Count == 0 ? "All is well" : string.Join(". ", away.Signals.Take(3).Select(Simulation.SignalText));
		ui.Text(alerts, -150, -6, 16, away.Signals.Count == 0 ? Palette.Good : Palette.Warn);
		ui.Button("OK ENTER", -150, -80, 200, 40, () => { App.Away = null; ui.Clear(); }, Keys.Enter, 16);
	}

	public override void Leave()
	{
		_pet?.Destroy();
		_pet = null;
	}

	public override void Refresh() => App.OverlayUi.Clear();

	public override void Tick(float dt)
	{
		var pet = Sim.Pet!;
		var view = _pet!;
		bool egg = pet.Stage == LifeStage.Egg;
		var activity = pet.Current;
		string id = activity?.Id ?? "";
		if (id != _lastActivity || (id == "wander" && (_wanderTimer -= dt) < 0))
		{
			_lastActivity = id;
			_wanderTimer = 4;
			view.TargetX = id switch
			{
				"eat" => BowlX + 60,
				"drink" => WaterX + 60,
				"sleep" => BedX,
				"relief" => LitterX,
				"play_toy" or "play_together" => ToyX,
				"wander" => -500 + (float)((Sim.State.Time * 37) % 900),
				_ => view.TargetX,
			};
		}
		view.Update(dt, Sim.Catalog, pet);

		var species = Sim.Catalog.SpeciesOf(pet.Species);
		_identity.Set($"{pet.Name} the {species.Name}");
		string form = pet.Form == Form.None ? "" : $" {pet.Form}";
		_status.Set(egg ? "An egg" : $"{pet.Stage}{form}  Day {Math.Floor(Sim.AgeDays) + 1}  {Simulation.BandOf(Sim.Mood(pet))}  Weight {Simulation.WeightOf(pet)}");
		_activity.Set(egg ? $"Hatching in {TimeSpan.FromSeconds(Math.Max(0, Simulation.HatchSeconds - Sim.AgeSeconds)):mm\\:ss}" : pet.Away ? "At work" : activity is null ? "" : activity.Name);

		var signals = Sim.Signals();
		if (pet.Collapsed)
		{
			Sim.MarkCollapseSeen();
			_signal.Set($"COLLAPSED! {TimeSpan.FromSeconds(pet.CollapseRemaining):hh\\:mm} left. Vet: emergency care");
			_signal.Color(Palette.Bad);
		}
		else
		{
			_signal.Set(signals.Count == 0 ? "" : Simulation.SignalText(signals[0]));
			_signal.Color(Palette.Warn);
		}

		foreach (var (need, bar) in _needs) bar.Set(pet[need] / 100, dt);
		_mood.Set(Sim.Mood(pet) / 100, dt);
		_healthBar.Set(pet.Health / 100, dt);
		_health.Set($"{Sim.IllnessLabel(pet)}{(pet.Illness is null ? "" : "!")}  Care {pet.Care:0}");
		_supplies.Set($"Bowl {Sim.Home.Bowl.Count}/{Sim.BowlCapacity}  Water {Sim.Home.Water}/{Sim.WaterCapacity}");
		_mess.Set($"Mess {Sim.Home.Mess}");
		if (_shownMess != Sim.Home.Mess)
		{
			_shownMess = Sim.Home.Mess;
			for (int i = 0; i < _messMarks.Length; i++) _messMarks[i].SetVisible(i < _shownMess);
		}
		_sleep.Text.Set(pet.Asleep ? "Wake" : "Sleep");
		_sleep.Enabled = !egg;
	}
}

public sealed class CreateScreen : Screen
{
	public override string Name => "Create";
	static readonly int[] TypingKeys = [.. Enumerable.Range('A', 26), .. Enumerable.Range('0', 10), Keys.Space, Keys.Backspace];

	int _species, _coat, _pattern, _eyes, _build = 1;
	string _name = "";
	readonly List<string> _traits = [];
	PetView _preview = null!;
	Pet _previewPet = new();
	Label _nameLabel = null!, _error = null!;
	readonly Dictionary<string, UiButton> _traitButtons = [];
	readonly List<(Label Label, Func<string> Text)> _choices = [];

	public override void Build()
	{
		_choices.Clear();
		_traitButtons.Clear();
		var catalog = Sim.Catalog;
		if (_name.Length == 0) _name = Sim.RandomName();
		Title(Sim.Pet is { Dead: true } ? $"A new egg for generation {Sim.State.Generation + 1}" : "Create a new Hearthling", 273);
		Ui.Image(Art.Symbol(Glyph.Spark), -276, 272, 19, 19, 20, Palette.Accent);
		Ui.Image(Art.Symbol(Glyph.Spark), 276, 272, 19, 19, 20, Palette.Accent);
		Ui.Panel(-422, 23, 390, 410);
		Section("Customize", Glyph.Feather, -590, 199);
		Ui.Panel(421, 103, 398, 250);
		Section("Personality (up to 3)", Glyph.Heart, 246, 199);
		Ui.Panel(421, -135, 398, 198);
		Section("Species summary", Glyph.Book, 246, -66);
		Ui.Box(0, 7, 535, 438, Vector3.One, -17, "Art/UiGlow.png");
		Ui.Box(0, -144, 310, 55, new(0.29f, 0.17f, 0.28f), -14, "Art/Circle.png");
		Ui.Box(0, -138, 279, 43, new(0.68f, 0.39f, 0.36f), -13, "Art/Circle.png");
		Ui.Box(0, -136, 250, 32, new(0.46f, 0.28f, 0.34f), -12, "Art/Circle.png");
		Ui.Image(Art.Symbol(Glyph.Spark), -143, 82, 23, 23, 20, Palette.Accent);
		Ui.Image(Art.Symbol(Glyph.Spark), 132, 136, 18, 18, 20, Palette.Accent);

		float y = 149;
		Row("Species", ref y, () => catalog.Species[_species].Name, d => _species = Wrap(_species + d, catalog.Species.Count));
		Ui.Text("Name", -590, y, 20, Palette.Dim, centered: false);
		Ui.Panel(-426, y, 135, 36, 0, inset: true);
		_nameLabel = Ui.Text("", -426, y, 21, font: Ui.Bold);
		Ui.IconButton("Random", Art.Symbol(Glyph.Dice), -299, y, 100, 36, () => _name = Sim.RandomName(), tint: Palette.Accent);
		y -= 49;
		Row("Coat", ref y, () => PetView.CoatNames[_coat], d => _coat = Wrap(_coat + d, Simulation.CoatCount));
		Row("Pattern", ref y, () => PetView.PatternNames[_pattern], d => _pattern = Wrap(_pattern + d, Simulation.PatternCount));
		Row("Eyes", ref y, () => PetView.EyeNames[_eyes], d => _eyes = Wrap(_eyes + d, Simulation.EyeCount));
		Row("Build", ref y, () => PetView.BuildNames[_build], d => _build = Wrap(_build + d, Simulation.BuildCount));
		Ui.Text("Type your pet's name. Use the arrow keys\nto browse species.", -589, y - 3, 17, Palette.Dim, centered: false);

		for (int i = 0; i < catalog.Traits.Count; i++)
		{
			var trait = catalog.Traits[i];
			float tx = 294 + (i % 3) * 127, ty = 153 - (i / 3) * 44;
			var button = Ui.Button(trait.Name, tx, ty, 119, 36, () => ToggleTrait(trait.Id), 0, 18);
			_traitButtons[trait.Id] = button;
		}
		_choices.Add((Ui.Text("", 248, -106, 24, Palette.Ink, centered: false, font: Ui.Bold), () => catalog.Species[_species].Name));
		_choices.Add((Ui.Text("", 248, -136, 18, Palette.Dim, centered: false), () =>
			$"Lives about {catalog.Species[_species].LifespanDays:0} days"));
		for (int i = 0; i < catalog.Species.Max(species => species.Needs.Count); i++)
		{
			int need = i;
			_choices.Add((Ui.Text("", 248, -162 - 20 * i, 16, Palette.Dim, centered: false), () => SpeciesNeed(need)));
		}
		_error = Ui.Text("", 0, -241, 19, Palette.Warn);
		Ui.IconButton("Hatch", Art.Hud(Icon.Egg), 0, -289, 285, 60, Hatch, Keys.Enter, "Enter", primary: true);
		if (Sim.State.Memorial.Count > 0) Ui.IconButton("Memorial", Art.Symbol(Glyph.Book), -489, -289, 166, 43, () => App.Show(new MemorialScreen()), tint: Palette.Accent);

		_preview = new PetView(App.World);
		_preview.BaseY = -133;
		_preview.TargetX = 0;
	}

	void Section(string title, Glyph icon, float x, float y)
	{
		Ui.Image(Art.Symbol(icon), x + 10, y, 24, 24, 20, Palette.Accent);
		Ui.Text(title, x + 31, y, 23, Palette.Accent, centered: false, font: Ui.Display);
	}

	string SpeciesNeed(int index)
	{
		var needs = Sim.Catalog.Species[_species].Needs;
		if (index >= needs.Count) return "";
		var (name, multiplier) = needs.ElementAt(index);
		return $"{char.ToUpperInvariant(name[0])}{name[1..]}  ×{multiplier:0.##}";
	}

	void Row(string caption, ref float y, Func<string> text, Action<int> change)
	{
		Ui.Text(caption, -590, y, 20, Palette.Dim, centered: false);
		Ui.Panel(-373, y, 242, 36, 0, inset: true);
		Ui.Button("<", -474, y, 37, 33, () => change(-1), 0, 21);
		var label = Ui.Text("", -373, y, 21, font: Ui.Bold);
		Ui.Button(">", -272, y, 37, 33, () => change(1), 0, 21);
		_choices.Add((label, text));
		y -= 50;
	}

	static int Wrap(int value, int count) => ((value % count) + count) % count;

	void ToggleTrait(string id)
	{
		if (_traits.Remove(id)) return;
		var trait = Sim.Catalog.Trait(id);
		if (_traits.Count >= Simulation.MaxTraits) { _error.Set("Choose at most three traits."); return; }
		if (trait.Opposes is not null && _traits.Contains(trait.Opposes)) { _error.Set($"{trait.Name} and {Sim.Catalog.Trait(trait.Opposes).Name} cannot be combined."); return; }
		_traits.Add(id);
	}

	CreateRequest Request() => new(Sim.Catalog.Species[_species].Id, _name, _coat, _pattern, _eyes, _build, [.. _traits]);

	void Hatch()
	{
		var request = Request();
		var result = Sim.Pet is { Dead: true } ? Sim.StartNewGeneration(request) : Sim.CreatePet(request);
		if (!result.Ok) { _error.Set(result.Message); return; }
		App.Act(result);
		App.Show(new HomeScreen());
	}

	public override void Leave() => _preview?.Destroy();

	public override void Tick(float dt)
	{
		foreach (int key in TypingKeys)
		{
			if (!Ui.Pressed(key)) continue;
			if (key == Keys.Backspace) { if (_name.Length > 0) _name = _name[..^1]; }
			else if (_name.Length < Simulation.MaxName)
				_name += _name.Length == 0 ? ((char)key).ToString() : char.ToLowerInvariant((char)key).ToString();
		}
		if (Ui.Pressed(Keys.Left)) _species = Wrap(_species - 1, Sim.Catalog.Species.Count);
		if (Ui.Pressed(Keys.Right)) _species = Wrap(_species + 1, Sim.Catalog.Species.Count);
		_nameLabel.Set(_name.Length == 0 ? "?" : _name);
		foreach (var (label, text) in _choices) label.Set(text());
		foreach (var (id, button) in _traitButtons) button.Toggled = _traits.Contains(id);

		_previewPet.Species = Sim.Catalog.Species[_species].Id;
		_previewPet.Stage = LifeStage.Adult;
		_previewPet.Look.Coat = _coat;
		_previewPet.Look.Pattern = _pattern;
		_previewPet.Look.Eyes = _eyes;
		_previewPet.Look.Build = _build;
		_preview.Update(dt, Sim.Catalog, _previewPet, 1.61f);
	}
}
