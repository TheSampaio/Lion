using Hearthling.Sim;

namespace Hearthling;

public sealed class VetScreen : Screen
{
	public override string Name => "Vet";
	Label _state = null!, _vaccine = null!;
	Bar _severity = null!, _health = null!;
	UiButton _emergency = null!;

	public override void Build()
	{
		NavBar();
		Title("Vet clinic");
		var b = Sim.Catalog.Balance;
		_state = Ui.Text("", 0, 200, 22);
		_health = Ui.Bar("Health", -260, 160, 520);
		_severity = Ui.Bar("Illness", -260, 130, 520);
		_vaccine = Ui.Text("", 0, 90, 16, Palette.Dim);
		Ui.Button("DIAGNOSE  FREE", 0, 30, 360, 44, () => App.Act(Sim.Diagnose()), Keys.Letter('D'), 16);
		Ui.Button($"TREAT  {b.VetTreatmentCost}", 0, -24, 360, 44, () => App.Act(Sim.Treat()), Keys.Letter('T'), 16);
		Ui.Button($"VACCINE  {b.VaccineCost}", 0, -78, 360, 44, () => App.Act(Sim.Vaccinate()), Keys.Letter('V'), 16);
		_emergency = Ui.Button("", 0, -150, 420, 50, () => App.Act(Sim.EmergencyCare()), Keys.Letter('E'), 17);
		Ui.Text("Medicine from the shop is cheaper, if you know what is wrong.", 0, -220, 15, Palette.Dim);
	}

	public override void Tick(float dt)
	{
		var pet = Sim.Pet!;
		_state.Set(pet.Collapsed ? $"{pet.Name} has collapsed!" : $"{pet.Name}: {Sim.IllnessLabel(pet)}");
		_state.Color(pet.Collapsed ? Palette.Bad : pet.Illness is null ? Palette.Good : Palette.Warn);
		_health.Set(pet.Health / 100, dt);
		_severity.Set((pet.Illness?.Severity ?? 0) / 100, dt, Palette.Bad);
		_vaccine.Set(Sim.State.Time < pet.VaccineUntil ? $"Vaccinated for {(pet.VaccineUntil - Sim.State.Time) / Simulation.Day:0.0} more days" : "Not vaccinated");
		_emergency.Text.Set(Sim.EmergencyIsFree ? "EMERGENCY CARE  FREE ONCE" : $"EMERGENCY CARE  {Sim.Catalog.Balance.EmergencyCost}");
		_emergency.Enabled = pet.Collapsed || pet.Health < 20;
	}
}

public sealed class StatusScreen : Screen
{
	public override string Name => "Status";

	public override void Build()
	{
		NavBar();
		var pet = Sim.Pet!;
		var c = Sim.Catalog;
		var species = c.SpeciesOf(pet.Species);
		Title($"{pet.Name} the {species.Name}");
		float y = 210;
		void Line(string text) { Ui.Text(text, -600, y, 15, Palette.Ink, centered: false); y -= 28; }
		Line($"Stage {pet.Stage}{(pet.Form == Form.None ? "" : " / " + pet.Form)}  Age {Sim.AgeDays:0.0} days  Generation {Sim.State.Generation}");
		Line($"Care score {pet.Care:0}  Mood {Sim.Mood(pet):0} {Simulation.BandOf(Sim.Mood(pet))}  Health {pet.Health:0}");
		Line($"Weight {pet.Weight * species.IdealWeightKg:0.00} kg <{Simulation.WeightOf(pet)}>");
		Line($"Traits: {(pet.Traits.Count == 0 ? "none" : string.Join(" ", pet.Traits.Select(t => c.Trait(t).Name)))}");
		Line($"Loves {string.Join(" and ", pet.Likes.Select(Sim.NameOf))}. Dislikes {string.Join(" ", pet.Dislikes.Select(Sim.NameOf))}");
		Line(pet.Stage >= LifeStage.Elder ? "In its golden years." : $"Elder at about day {Sim.ElderStartDays(pet):0}");
		Line($"Illness risk now {Sim.IllnessChance(pet) * 100:0.0} in 100 per hour");
		y -= 8;
		Ui.Text("Moodlets", -600, y, 18, Palette.Accent, centered: false); y -= 28;
		var moodlets = pet.Moodlets.Concat(Sim.ConditionMoodlets(pet)).Take(6).ToList();
		if (moodlets.Count == 0) Line("none");
		foreach (var m in moodlets)
			Line($"{m.Name} {(m.Value > 0 ? "+" : "")}{m.Value:0}{(m.Remaining > 0 ? $"  {m.Remaining / 3600:0.0} h" : "")}");

		float ly = 210;
		Ui.Text("Recent events", 120, ly, 18, Palette.Accent, centered: false); ly -= 28;
		foreach (var entry in Enumerable.Reverse(Sim.State.Log).Take(14))
		{
			Ui.Text(entry.Text, 120, ly, 13, Palette.Dim, centered: false);
			ly -= 24;
		}
	}
}

public sealed class SettingsScreen : Screen
{
	public override string Name => "Settings";
	bool _confirm;

	public override void Build()
	{
		NavBar();
		Title("Settings");
		Ui.Text("Pace: how fast pet time runs", 0, 190, 18);
		float x = -220;
		foreach (var (name, pace) in new[] { ("Gentle x0.5", 0.5f), ("Normal x1", 1f), ("Brisk x2", 2f) })
		{
			float value = pace;
			var button = Ui.Button(name, x, 140, 200, 40, () => { Sim.State.Pace = value; App.Act(Outcome.Done($"Pace set to {name}.")); }, 0, 15);
			button.Toggled = Math.Abs(Sim.State.Pace - pace) < 0.01f;
			x += 220;
		}
		if (App.TimeScale != 1) Ui.Text($"Verification time scale x{App.TimeScale:0} is active", 0, 90, 15, Palette.Warn);
		Ui.Text("Everything saves automatically.", 0, 40, 15, Palette.Dim);
		var reset = Ui.Button(_confirm ? "REALLY RESET? CLICK AGAIN" : "RESET THE WORLD", 0, -120, 380, 44, () =>
		{
			if (!_confirm) { _confirm = true; Refresh(); return; }
			App.ResetWorld();
		}, 0, 15);
		if (_confirm) reset.Toggled = true;
	}
}

public sealed class MemorialScreen : Screen
{
	public override string Name => "Memorial";

	public override void Build()
	{
		var pet = Sim.Pet;
		bool alive = pet is { Dead: false };
		Ui.Image(Art.Scene(Backdrop.Orchard), 0, 0, 1280, 660, -20, new System.Numerics.Vector3(0.42f, 0.36f, 0.46f));
		if (alive) NavBar();
		Title("Memorial garden", 290);
		if (pet is { Dead: true })
		{
			Ui.Text(pet.Cause == DeathCause.OldAge ? $"{pet.Name} lived a full life. Goodbye, friend." : $"{pet.Name} is gone. It needed more care.", 0, 240, 20, pet.Cause == DeathCause.OldAge ? Palette.Good : Palette.Warn);
		}
		float y = 190;
		foreach (var entry in Enumerable.Reverse(Sim.State.Memorial).Take(9))
		{
			Ui.Box(0, y, 1100, 40, Palette.Panel, -5);
			string cause = entry.Cause == DeathCause.OldAge ? "old age" : "neglect";
			Ui.Text($"Gen {entry.Generation}  {entry.Name}  {Sim.Catalog.SpeciesOf(entry.Species).Name}{(entry.Form == Form.None ? "" : " " + entry.Form)}  {entry.AgeDays:0.0} days  {cause}  care {entry.Care:0}", 0, y - 7, 16);
			y -= 46;
		}
		if (Sim.State.Memorial.Count == 0) Ui.Text("No one rests here yet.", 0, 120, 18, Palette.Dim);
		if (!alive)
			Ui.Button("A NEW EGG  ENTER", 0, -290, 300, 48, () => App.Show(new CreateScreen()), Keys.Enter, 17);
	}
}
