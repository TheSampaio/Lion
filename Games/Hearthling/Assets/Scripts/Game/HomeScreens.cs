using System.Numerics;
using Hearthling.Sim;

namespace Hearthling;

public sealed class HomeScreen : Screen
{
	public override string Name => "Home";
	const float BedX = -520, BowlX = -385, WaterX = -255, LitterX = 230, ToyX = 60, FloorY = -170;

	PetView _pet = null!;
	Label _identity = null!, _status = null!, _activity = null!, _signal = null!, _home = null!, _health = null!;
	readonly List<(Need Need, Bar Bar)> _needs = [];
	Bar _mood = null!, _healthBar = null!;
	UiButton _sleep = null!;
	float _wanderTimer;
	string _lastActivity = "";

	public override void Build()
	{
		_needs.Clear();
		_lastActivity = "";
		NavBar();
		var pet = Sim.Pet!;
		Ui.Box(-150, 10, 940, 500, new Vector3(0.20f, 0.21f, 0.30f), -20);
		Ui.Box(-150, -195, 940, 90, new Vector3(0.28f, 0.22f, 0.20f), -19);
		Ui.Text(Sim.Catalog.House(Sim.Home.House).Name, -150, 238, 16, Palette.Dim);

		Furniture(FurnitureRole.Bed, BedX, -200, 140, 44);
		Furniture(FurnitureRole.Bowl, BowlX, -215, 64, 26);
		Furniture(FurnitureRole.Water, WaterX, -215, 64, 26);
		Furniture(FurnitureRole.Litter, LitterX, -205, 120, 36);
		float decorX = -470;
		foreach (string id in Sim.Home.Placed.Where(id => Sim.Catalog.Item(id).Role == FurnitureRole.Decor))
		{
			Ui.Box(decorX, 40, 90, 90, PetView.ItemColor(id), -15);
			Ui.Text(Sim.NameOf(id), decorX, -16, 13, Palette.Dim);
			decorX += 130;
		}
		for (int i = 0; i < Sim.Home.Mess; i++) Ui.Box(120 + i * 40, -228, 26, 12, new Vector3(0.45f, 0.35f, 0.15f), -10, "Art/Circle.png");

		_identity = Ui.Text("", -150, 205, 22, Palette.Ink);
		_status = Ui.Text("", -150, 178, 16, Palette.Dim);
		_activity = Ui.Text("", -150, 145, 18, Palette.Ink);
		_signal = Ui.Text("", -150, 115, 18, Palette.Warn);

		float y = 250;
		foreach (Need need in Enum.GetValues<Need>())
		{
			_needs.Add((need, Ui.Bar(need.ToString(), 360, y, 260)));
			y -= 28;
		}
		y -= 8;
		_mood = Ui.Bar("Mood", 360, y, 260); y -= 28;
		_healthBar = Ui.Bar("Health", 360, y, 260); y -= 34;
		_health = Ui.Text("", 355, y, 14, Palette.Ink, centered: false); y -= 24;
		_home = Ui.Text("", 355, y, 13, Palette.Dim, centered: false);

		float x = -560;
		void Action(string label, int key, Action click) { Ui.Button(label, x, -295, 128, 40, click, key, 15); x += 140; }
		Action("FEED F", Keys.Letter('F'), () => Pick("Feed", [ItemCategory.Food, ItemCategory.Snack], id => App.Act(Sim.Command(CommandKind.Feed, id))));
		Action("DRINK D", Keys.Letter('D'), () => Pick("Drink", [ItemCategory.Drink], id => App.Act(Sim.Command(CommandKind.Drink, id))));
		Action("PET P", Keys.Letter('P'), () => App.Act(Sim.Command(CommandKind.Pet)));
		Action("PLAY G", Keys.Letter('G'), PickToy);
		Action("BATHE B", Keys.Letter('B'), () => Pick("Bathe with", [ItemCategory.Hygiene], id => App.Act(Sim.Command(CommandKind.Bathe, id))));
		Action("CLEAN C", Keys.Letter('C'), () => App.Act(Sim.Clean()));
		_sleep = Ui.Button("SLEEP S", x, -295, 128, 40, () => App.Act(Sim.Pet!.Asleep ? Sim.Wake() : Sim.Sleep()), Keys.Letter('S'), 15); x += 140;
		Action("MEDS M", Keys.Letter('M'), () => Pick("Give medicine", [ItemCategory.Medicine], id => App.Act(Sim.GiveMedicine(id))));
		Action("FILL W", Keys.Letter('W'), FillBowls);

		_pet = new PetView(App.World);
		_pet.BaseY = FloorY;
		_pet.TargetX = -100;
		if (App.Away is { } away) ShowAway(away);
	}

	void Furniture(FurnitureRole role, float x, float y, float w, float h)
	{
		if (Sim.PlacedFor(role) is not { } id) return;
		Ui.Box(x, y, w, h, PetView.ItemColor(id), -12, role is FurnitureRole.Bowl or FurnitureRole.Water ? "Art/Circle.png" : "Art/Pixel.png");
		Ui.Text(Sim.NameOf(id), x, y - h / 2 - 18, 12, Palette.Dim);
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
		ui.Box(-150, 0, 420, height, Palette.PanelDark, 0);
		ui.Text(title, -150, height / 2 - 40, 22, Palette.Accent);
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
		ui.Box(-150, 20, 560, 300, Palette.PanelDark, 0);
		ui.Text("While you were away", -150, 140, 24, Palette.Accent);
		var time = TimeSpan.FromSeconds(away.Seconds);
		ui.Text($"{(int)time.TotalHours} h {time.Minutes} min passed", -150, 100, 18);
		ui.Text($"Meals {away.Meals}  Drinks {away.Drinks}  Accidents {away.Accidents}", -150, 64, 18);
		ui.Text($"Illnesses {away.Illnesses}  Toys broken {away.ToysBroken}", -150, 34, 18);
		string alerts = away.Signals.Count == 0 ? "All is well" : string.Join(". ", away.Signals.Take(3).Select(Simulation.SignalText));
		ui.Text(alerts, -150, -6, 16, away.Signals.Count == 0 ? Palette.Good : Palette.Warn);
		ui.Button("OK ENTER", -150, -80, 200, 40, () => { App.Away = null; ui.Clear(); }, Keys.Enter, 16);
	}

	public override void Leave() => _pet?.Destroy();

	public override void Tick(float dt)
	{
		var pet = Sim.Pet!;
		bool egg = pet.Stage == LifeStage.Egg;
		var activity = pet.Current;
		string id = activity?.Id ?? "";
		if (id != _lastActivity || (id == "wander" && (_wanderTimer -= dt) < 0))
		{
			_lastActivity = id;
			_wanderTimer = 4;
			_pet.TargetX = id switch
			{
				"eat" => BowlX + 60,
				"drink" => WaterX + 60,
				"sleep" => BedX,
				"relief" => LitterX,
				"play_toy" or "play_together" => ToyX,
				"wander" => -500 + (float)((Sim.State.Time * 37) % 900),
				_ => _pet.TargetX,
			};
		}
		_pet.Update(dt, Sim.Catalog, pet, pet.Asleep, pet.Illness is not null);
		_pet.BaseY = pet.Away ? -2000 : FloorY;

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

		foreach (var (need, bar) in _needs) bar.Set(pet[need] / 100);
		_mood.Set(Sim.Mood(pet) / 100);
		_healthBar.Set(pet.Health / 100);
		_health.Set($"{Sim.IllnessLabel(pet)}{(pet.Illness is null ? "" : "!")}  Care {pet.Care:0}");
		_home.Set($"Bowl {Sim.Home.Bowl.Count}/{Sim.BowlCapacity} Water {Sim.Home.Water}/{Sim.WaterCapacity} Mess {Sim.Home.Mess}");
		_sleep.Text.Set(pet.Asleep ? "WAKE S" : "SLEEP S");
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
		Title(Sim.Pet is { Dead: true } ? $"Generation {Sim.State.Generation + 1}: a new egg" : "A new Hearthling", 300);

		float y = 220;
		Row("Species", ref y, () => catalog.Species[_species].Name, d => _species = Wrap(_species + d, catalog.Species.Count));
		Ui.Text("Name", -560, y - 6, 16, Palette.Dim, centered: false);
		Ui.Box(-330, y, 220, 34, Palette.PanelDark, 0);
		_nameLabel = Ui.Text("", -330, y - 8, 20);
		Ui.Button("RANDOM", -150, y, 110, 34, () => _name = Sim.RandomName(), 0, 14);
		y -= 56;
		Row("Coat", ref y, () => PetView.CoatNames[_coat], d => _coat = Wrap(_coat + d, Simulation.CoatCount));
		Row("Pattern", ref y, () => PetView.PatternNames[_pattern], d => _pattern = Wrap(_pattern + d, Simulation.PatternCount));
		Row("Eyes", ref y, () => PetView.EyeNames[_eyes], d => _eyes = Wrap(_eyes + d, Simulation.EyeCount));
		Row("Build", ref y, () => PetView.BuildNames[_build], d => _build = Wrap(_build + d, Simulation.BuildCount));
		Ui.Text("Type a name. Arrows change the species.", -380, y, 14, Palette.Dim);

		Ui.Text("Personality: up to 3", 380, 230, 18, Palette.Accent);
		for (int i = 0; i < catalog.Traits.Count; i++)
		{
			var trait = catalog.Traits[i];
			float tx = 260 + (i % 3) * 125, ty = 190 - (i / 3) * 46;
			var button = Ui.Button(trait.Name, tx, ty, 118, 38, () => ToggleTrait(trait.Id), 0, 14);
			_traitButtons[trait.Id] = button;
		}
		_choices.Add((Ui.Text("", 380, -30, 14, Palette.Dim), SpeciesBlurb));
		_error = Ui.Text("", 0, -230, 16, Palette.Warn);
		Ui.Button("HATCH  ENTER", 0, -290, 260, 48, Hatch, Keys.Enter, 18);
		if (Sim.State.Memorial.Count > 0) Ui.Button("MEMORIAL", -460, -290, 180, 40, () => App.Show(new MemorialScreen()), 0, 15);

		_preview = new PetView(App.World);
		_preview.BaseY = -120;
		_preview.TargetX = -60;
	}

	string SpeciesBlurb()
	{
		var s = Sim.Catalog.Species[_species];
		var needs = s.Needs.Select(n => $"{n.Key} x{n.Value:0.##}");
		return $"{s.Name}: lives about {s.LifespanDays:0} days. {string.Join(" ", needs)}";
	}

	void Row(string caption, ref float y, Func<string> text, Action<int> change)
	{
		Ui.Text(caption, -560, y - 6, 16, Palette.Dim, centered: false);
		Ui.Button("<", -400, y, 40, 34, () => change(-1), 0, 18);
		var label = Ui.Text("", -300, y - 8, 18);
		Ui.Button(">", -200, y, 40, 34, () => change(1), 0, 18);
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
		_previewPet.Look = new Appearance { Coat = _coat, Pattern = _pattern, Eyes = _eyes, Build = _build };
		_preview.Update(dt, Sim.Catalog, _previewPet, false, false, 1.3f);
	}
}
