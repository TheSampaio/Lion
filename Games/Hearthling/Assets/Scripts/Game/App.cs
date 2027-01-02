using System.Numerics;
using Hearthling.Sim;
using Lion.Engine;

namespace Hearthling;

/// <summary>
/// The only Lion behaviour: loads data and the save, runs offline catch-up and the daily allowance,
/// advances the simulation by real time, and drives the active screen. Fields mirror the live state for
/// automation (UI-08).
/// </summary>
public sealed class App : Behaviour
{
	[Editable] public string Screen = "";
	[Editable] public string Stage = "";
	[Editable] public int Coins;
	[Editable] public float Mood;
	[Editable] public float Health;
	[Editable] public string Activity = "";
	[Editable] public string Signal = "";
	[Editable] public string Toast = "";
	[Editable] public float TimeScale = 1;

	public Simulation Sim { get; private set; } = null!;
	public Ui ScreenUi { get; private set; } = null!;
	public Ui OverlayUi { get; private set; } = null!;
	public AwaySummary? Away { get; set; }
	public Scene World { get; private set; }

	Ui _chrome = null!;
	SaveStore _store = null!;
	Screen? _current;
	Label _top = null!, _coins = null!, _toast = null!;
	Label _day = null!, _clock = null!, _weather = null!, _generation = null!;
	UiSurface _toastBack = null!;
	double _saveTimer;
	float _toastTimer;
	int _noticeSerial;
	Pet? _reportedDeath;

	public override bool UpdatesWhenPaused => true;

	public override void OnAwake()
	{
		World = Entity.Scene;
		if (!Application.IsEditor)
		{
			Window.Title = "Hearthling";
			Window.BackgroundColor = Palette.PanelDark;
			Window.ShowFrameStats = false;
			Window.SetResizable(true);
		}
		if (float.TryParse(Environment.GetEnvironmentVariable("HEARTHLING_TIME_SCALE"), System.Globalization.CultureInfo.InvariantCulture, out float scale) &&
			float.IsFinite(scale) && scale > 0)
			TimeScale = scale;

		var catalog = Catalog.Load(Resources.ReadText);
		_store = new SaveStore(SaveStore.DefaultDirectory(Environment.GetEnvironmentVariable("HEARTHLING_SAVE_DIR")), catalog);
		var loaded = _store.Load();
		GameState state;
		if (loaded.State is { } saved)
		{
			state = saved;
			Sim = new Simulation(catalog, state);
			double away = (DateTime.UtcNow - state.SavedUtc).TotalSeconds;
			var summary = Sim.CatchUp(away);
			if (summary.Seconds > 300 && Sim.Pet is { Dead: false }) Away = summary;
		}
		else
		{
			ulong seed = (ulong)DateTime.UtcNow.Ticks;
			if (ulong.TryParse(Environment.GetEnvironmentVariable("HEARTHLING_SEED"), out ulong fixedSeed)) seed = fixedSeed;
			state = Simulation.NewGame(catalog, seed, DateTime.Now.TimeOfDay.TotalSeconds);
			Sim = new Simulation(catalog, state);
		}
		_noticeSerial = state.NoticeSerial;
		_reportedDeath = Sim.Pet is { Dead: true } dead ? dead : null;

		_chrome = new Ui(World, 400);
		ScreenUi = new Ui(World, 0);
		OverlayUi = new Ui(World, 300);
		var shell = new Ui(World, -100);
		shell.Panel(0, 0, 1264, 710);
		shell.Box(0, 35, 1240, 600, Vector3.One, 0, "Art/UiGlow.png");
		_chrome.Panel(0, 338, 1244, 34, 0, inset: true);
		_chrome.Image(Art.Symbol(Glyph.Fire), -595, 338, 25, 25, 20, Palette.Accent);
		_chrome.Text("Hearthling", -577, 338, 24, Palette.Accent, centered: false, font: Ui.Display);
		_top = _chrome.Text("", -407, 338, 18, Palette.Ink, centered: false, font: Ui.Bold);
		_day = ChromeStat(Glyph.Calendar, -108);
		_clock = ChromeStat(Glyph.Clock, 14);
		_weather = ChromeStat(Glyph.Weather, 140);
		_generation = ChromeStat(Glyph.Sprout, 303);
		_chrome.Panel(533, 338, 163, 30, 3);
		_chrome.Image(Art.Hud(Icon.Coin), 474, 338, 23, 23, 20);
		_coins = _chrome.Text("", 493, 338, 18, Palette.Warn, centered: false, font: Ui.Bold);
		_toastBack = _chrome.Surface(0, -345, 760, 21, Skin.Inset, 0);
		_toastBack.Entity.SetVisible(false);
		_toast = _chrome.Text("", 0, -345, 16, Palette.Ink);

		var daily = Sim.ClaimDaily(DateOnly.FromDateTime(DateTime.Now));
		if (daily.Ok) ShowToast("Daily allowance " + daily.Message, true);
		if (loaded.Source != LoadSource.Save) ShowToast(loaded.Message, false);
		Show(Sim.Pet is null ? new CreateScreen() : Sim.Pet.Dead ? new MemorialScreen() : new HomeScreen());
		Save();
	}

	Label ChromeStat(Glyph icon, float x)
	{
		_chrome.Image(Art.Symbol(icon), x, 338, 20, 20, 20, Palette.Accent);
		return _chrome.Text("", x + 16, 338, 17, Palette.Dim, centered: false);
	}

	public override void OnUpdate(float deltaTime)
	{
		Ui.BeginFrame();
		Sim.Advance(Simulation.PetSeconds(deltaTime, Sim.State.Pace, TimeScale));
#if DEBUG
		// Development players only: skip ahead to reach later life stages while testing.
		if (Ui.Pressed(Keys.F9)) { Sim.Advance(Simulation.Hour); ShowToast("Debug: one pet hour passed", true); }
		if (Ui.Pressed(Keys.F10)) { Sim.Advance(Simulation.Day); ShowToast("Debug: one pet day passed", true); }
#endif

		if (Sim.Pet is { Dead: true } dead && dead != _reportedDeath)
		{
			_reportedDeath = dead;
			Save();
			Show(new MemorialScreen());
		}
		if (Sim.State.NoticeSerial != _noticeSerial)
		{
			_noticeSerial = Sim.State.NoticeSerial;
			ShowToast(Sim.State.Notice, true);
		}

		try
		{
			bool overlayOpen = OverlayUi.Active;
			ScreenUi.Update(deltaTime, acceptInput: !overlayOpen);
			if (overlayOpen) OverlayUi.Update(deltaTime);
			_current?.Tick(deltaTime);
		}
		catch (Exception exception) when (exception is InvalidOperationException or NullReferenceException or ArgumentException or IndexOutOfRangeException)
		{
			// A presentation fault must not stop the behaviour, which would freeze the pet's world.
			Log.Error($"Hearthling screen {Screen} failed and was rebuilt: {exception.Message}");
			Save();
			Show(Sim.Pet is null ? new CreateScreen() : Sim.Pet.Dead ? new MemorialScreen() : new HomeScreen());
		}

		_toastTimer -= deltaTime;
		if (_toastTimer <= 0 && Toast.Length > 0)
		{
			Toast = "";
			_toast.Set("");
			_toastBack.Entity.SetVisible(false);
		}
		RefreshChrome();

		_saveTimer += deltaTime;
		if (_saveTimer >= 60) Save();
	}

	public override void OnDestroy()
	{
		if (Sim is not null) Save();
	}

	void RefreshChrome()
	{
		var pet = Sim.Pet;
		Coins = Sim.State.Coins;
		_coins.Set($"Coins {Coins}");
		string clock = TimeSpan.FromSeconds(Sim.TimeOfDay).ToString(@"hh\:mm");
		_day.Set($"Day {Math.Max(1, Math.Floor(Sim.AgeDays) + 1)}");
		_clock.Set(clock);
		_weather.Set(Sim.Weather.Name);
		_generation.Set($"Gen {Sim.State.Generation}");
		if (pet is null) { _top.Set(""); Stage = ""; return; }
		Stage = pet.Stage.ToString();
		Mood = Sim.Mood(pet);
		Health = pet.Health;
		Activity = pet.Current?.Name ?? "";
		var signals = Sim.Signals();
		Signal = signals.Count > 0 ? signals[0] : "";
		_top.Set(pet.Dead
			? $"{pet.Name} - in memory"
			: $"{pet.Name}  /  {Sim.Catalog.SpeciesOf(pet.Species).Name}");
	}

	public void ShowToast(string message, bool ok)
	{
		if (string.IsNullOrEmpty(message)) return;
		Toast = message;
		_toast.Set(message);
		_toastBack.Entity.SetVisible(true);
		_toast.Color(ok ? Palette.Ink : Palette.Warn);
		_toastTimer = 4;
	}

	/// <summary>Reports a command's result and saves, as every command does (SAVE-04).</summary>
	public void Act(Outcome outcome)
	{
		ShowToast(outcome.Message, outcome.Ok);
		// The simulation's own notice for the same action would repeat the toast.
		_noticeSerial = Sim.State.NoticeSerial;
		Save();
		_current?.Refresh();
	}

	public void Save()
	{
		_saveTimer = 0;
		try
		{
			_store.Save(Sim.State, DateTime.UtcNow);
		}
		catch (IOException exception)
		{
			Log.Warning($"Hearthling could not save: {exception.Message}");
		}
	}

	public void Show(Screen screen)
	{
		_current?.Leave();
		OverlayUi.Clear();
		ScreenUi.Clear();
		_current = screen;
		screen.App = this;
		Screen = screen.Name;
		screen.Build();
	}

	/// <summary>Starts over with an empty world, keeping nothing but the memorial.</summary>
	public void ResetWorld()
	{
		var memorial = Sim.State.Memorial;
		var state = Simulation.NewGame(Sim.Catalog, (ulong)DateTime.UtcNow.Ticks, DateTime.Now.TimeOfDay.TotalSeconds);
		state.Memorial = memorial;
		Sim = new Simulation(Sim.Catalog, state);
		_noticeSerial = state.NoticeSerial;
		_reportedDeath = null;
		Save();
		Show(new CreateScreen());
	}
}

/// <summary>A screen builds its entities into <see cref="App.ScreenUi"/> and updates them each frame.</summary>
public abstract class Screen
{
	public App App = null!;
	protected Ui Ui => App.ScreenUi;
	protected Simulation Sim => App.Sim;
	public abstract string Name { get; }
	public abstract void Build();
	public virtual void Tick(float dt) { }
	public virtual void Leave() { }

	/// <summary>Rebuilds after a change in lists, such as a purchase.</summary>
	public virtual void Refresh()
	{
		Leave();
		App.OverlayUi.Clear();
		Ui.Clear();
		Build();
	}

	static readonly (string Label, Glyph Icon, int Key, Func<Screen> Make)[] Destinations =
	[
		("Home", Glyph.Home, Keys.Escape, () => new HomeScreen()),
		("Shop", Glyph.Shop, Keys.Digit(1), () => new ShopScreen()),
		("Items", Glyph.Bag, Keys.Digit(2), () => new ItemsScreen()),
		("Wardrobe", Glyph.Shirt, Keys.Digit(3), () => new WardrobeScreen()),
		("Vet", Glyph.Meds, Keys.Digit(4), () => new VetScreen()),
		("Games", Glyph.Games, Keys.Digit(5), () => new GamesScreen()),
		("Status", Glyph.Chart, Keys.Digit(6), () => new StatusScreen()),
		("Settings", Glyph.Settings, Keys.Digit(7), () => new SettingsScreen()),
	];

	protected void NavBar()
	{
		float x = -546;
		foreach (var (label, icon, key, make) in Destinations)
		{
			var button = Ui.IconButton(label, Art.Symbol(icon), x, 294, 146, 40, () => App.Show(make()),
				key, key == Keys.Escape ? null : ((char)key).ToString(), tint: Palette.Accent);
			button.Toggled = label == Name;
			x += 156;
		}
	}

	protected void Title(string text, float y = 255) => Ui.Text(text, 0, y, 34, Palette.Accent, font: Ui.Display);
}
