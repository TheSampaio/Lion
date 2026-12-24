namespace Hearthling.Sim;

public sealed partial class Simulation
{
	// ---- Health (HLTH-01, HLTH-02, HLTH-09..11) ---------------------------------------------------

	void UpdateHealth(Pet pet, float hours, double dt)
	{
		float change = 0;
		bool allAbove = pet.Needs.All(n => n > 30);
		if (allAbove && pet.Illness is null)
			change += B.HealthRegenPerHour * (WeightOf(pet) == WeightClass.Underweight ? 0.5f : 1);
		if (pet[Need.Hunger] <= 0) change -= B.StarvingHealthPerHour;
		if (pet[Need.Thirst] <= 0) change -= B.DehydratedHealthPerHour;
		if (pet[Need.Energy] <= 0) change -= B.ExhaustedHealthPerHour;
		if (WeightOf(pet) == WeightClass.Obese) change -= B.ObeseHealthPerHour;
		if (pet.Illness is { Severity: >= 50 } illness) change -= illness.Severity / 25;
		pet.Health = Math.Clamp(pet.Health + change * hours, 0, 100);

		if (pet.Collapsed)
		{
			if (pet.Health > 0)
			{
				pet.CollapseRemaining = -1;
				Notify("{0} pulled through the collapse.", pet.Name);
				return;
			}
			pet.CollapseRemaining -= dt;
			// Offline time cannot finish a collapse the player has never been shown (HLTH-11).
			if (_offline && !pet.CollapseSeen)
				pet.CollapseRemaining = Math.Max(pet.CollapseRemaining, B.OfflineGraceHours * Hour);
			if (pet.CollapseRemaining <= 0)
				Die(pet, DeathCause.Neglect);
		}
		else if (pet.Health <= 0)
		{
			pet.CollapseRemaining = B.CollapseHours * Hour;
			pet.CollapseSeen = false;
			Notify("{0} has collapsed! Get emergency care at the vet.", pet.Name);
		}
	}

	/// <summary>The presentation calls this once the collapse alert has been on screen.</summary>
	public void MarkCollapseSeen()
	{
		if (Pet is { Collapsed: true } pet) pet.CollapseSeen = true;
	}

	// ---- Illness (HLTH-03..07) --------------------------------------------------------------------

	/// <summary>The active illness causes, each a risk multiplier, from GDD 2.6.</summary>
	public List<(string Cause, float Multiplier)> RiskFactors(Pet pet)
	{
		var factors = new List<(string, float)>();
		if (pet[Need.Hygiene] < 30) factors.Add(("Hygiene", 3));
		if (pet[Need.Hunger] < 20) factors.Add(("Hunger", 2));
		if (Home.Mess > 0) factors.Add(("Mess", 2));
		if (pet[Need.Energy] < 15) factors.Add(("Tired", 1.5f));
		if (pet[Need.Comfort] < 30) factors.Add(("Comfort", 1.5f));
		if (WeightOf(pet) == WeightClass.Obese) factors.Add(("Overeat", 1.5f));
		else if (WeightOf(pet) == WeightClass.Overweight) factors.Add(("Overeat", 1));
		if (Weather.Cause is { } cause && !(Weather.Tag is { } tag && IsProtected(pet, tag))) factors.Add((cause, 1.5f));
		if (pet[Need.Fun] < 25 && pet[Need.Social] < 25) factors.Add(("Gloom", 1.5f));
		return factors;
	}

	public double IllnessChance(Pet pet)
	{
		double chance = B.IllnessBaseChance;
		foreach (var (_, multiplier) in RiskFactors(pet)) chance *= multiplier;
		chance *= Catalog.SpeciesOf(pet.Species).DiseaseRisk * Catalog.Stage(pet.Stage).DiseaseRisk;
		foreach (string trait in pet.Traits) chance *= Catalog.Trait(trait).DiseaseRisk;
		if (State.Time < pet.VaccineUntil) chance *= 0.5;
		return Math.Min(1, chance);
	}

	void RollIllness(Pet pet)
	{
		if (pet.Illness is not null || pet.Away) return;
		if (!_rng.Chance(IllnessChance(pet))) return;
		var causes = RiskFactors(pet).Select(f => f.Cause).ToHashSet();
		var weights = Catalog.Illnesses.Select(i => (double)i.BaseWeight + 3 * i.Causes.Count(causes.Contains)).ToList();
		int index = _rng.Weighted(weights);
		if (index >= 0) Infect(pet, Catalog.Illnesses[index].Id);
	}

	/// <summary>Starts an illness at a low severity. Tests use it to set up a case.</summary>
	public void Infect(Pet pet, string illness, float severity = 10)
	{
		if (pet.Illness is not null) return;
		pet.Illness = new Illness { Id = illness, Severity = severity };
		State.Stats.Illnesses++;
		Notify("{0} looks unwell.", pet.Name);
	}

	void UpdateIllness(Pet pet, float hours)
	{
		if (pet.Illness is not { } illness) return;
		var def = Catalog.Illness(illness.Id);
		bool recovering = def.RecoveryPerHour > 0 && def.Recovery switch
		{
			"sleep" => pet.Asleep,
			"happy" => pet[Need.Fun] > 60 && pet[Need.Social] > 60,
			_ => false,
		};
		if (recovering)
		{
			illness.Severity -= def.RecoveryPerHour * hours;
			if (illness.Severity <= 0)
			{
				pet.Illness = null;
				Notify("{0} got over the {1} on its own.", pet.Name, def.Name.ToLowerInvariant());
			}
			return;
		}
		illness.Severity = Math.Min(100, illness.Severity + def.GrowthPerHour * hours);
		if (illness.Severity >= 100 && def.EscalatesTo is { } worse)
		{
			pet.Illness = new Illness { Id = worse, Severity = 40 };
			Notify("{0} is getting worse.", pet.Name);
		}
	}

	public string IllnessLabel(Pet pet) => pet.Illness switch
	{
		null => "Healthy",
		{ Diagnosed: true } i => Catalog.Illness(i.Id).Name,
		_ => "Unwell",
	};

	// ---- Medicine and vet (HLTH-06, HLTH-08, HLTH-10) ---------------------------------------------

	public Outcome GiveMedicine(string itemId)
	{
		if (LivingPet() is not { } pet) return NoPet();
		if (Catalog.FindItem(itemId) is not { Category: ItemCategory.Medicine } item) return Outcome.Fail("That is not medicine.");
		if (!TakeUnit(itemId)) return Outcome.Fail($"You have no {item.Name}.");
		pet[Need.Comfort] += item.Comfort;
		if (pet.Illness?.Id == item.Cures)
		{
			pet.Illness = null;
			AddMoodlet(pet, "better", "Feeling better", 8, 6);
			Notify("{0} took the {1} and feels better.", pet.Name, item.Name);
			return Outcome.Done($"{item.Name} worked.");
		}
		Notify("{0} took the {1}, but it did not help.", pet.Name, item.Name);
		return Outcome.Fail("That medicine does not help.");
	}

	public Outcome Diagnose()
	{
		if (LivingPet() is not { } pet) return NoPet();
		if (pet.Illness is null) return Outcome.Done($"{pet.Name} is healthy.");
		pet.Illness.Diagnosed = true;
		var def = Catalog.Illness(pet.Illness.Id);
		return Outcome.Done($"Diagnosis: {def.Name}. Cure: {Catalog.Item(def.Cure).Name}.");
	}

	public Outcome Treat()
	{
		if (LivingPet() is not { } pet) return NoPet();
		if (pet.Illness is null) return Outcome.Fail($"{pet.Name} is not ill.");
		if (!Spend(B.VetTreatmentCost)) return Outcome.Fail($"Treatment costs {B.VetTreatmentCost} coins.");
		string name = Catalog.Illness(pet.Illness.Id).Name;
		pet.Illness = null;
		AddMoodlet(pet, "better", "Feeling better", 8, 6);
		if (!pet.Has("brave")) AddMoodlet(pet, "vet_fear", "Scared of the vet", pet.Has("timid") ? -10 : -4, 2);
		Notify("The vet cured {0}'s {1}.", pet.Name, name.ToLowerInvariant());
		return Outcome.Done("Treated.");
	}

	public Outcome Vaccinate()
	{
		if (LivingPet() is not { } pet) return NoPet();
		if (State.Time < pet.VaccineUntil) return Outcome.Fail("The vaccine is still working.");
		if (!Spend(B.VaccineCost)) return Outcome.Fail($"A vaccine costs {B.VaccineCost} coins.");
		pet.VaccineUntil = State.Time + B.VaccineDays * Day;
		Notify("{0} was vaccinated.", pet.Name);
		return Outcome.Done("Vaccinated for 10 days.");
	}

	public bool EmergencyIsFree => Pet is { EmergenciesUsed: 0 };

	/// <summary>Always available to a collapsed pet, even into debt (HLTH-10).</summary>
	public Outcome EmergencyCare()
	{
		if (LivingPet() is not { } pet) return NoPet();
		if (!pet.Collapsed && pet.Health >= 20) return Outcome.Fail("Emergency care is for a collapsed or critical pet.");
		if (pet.EmergenciesUsed > 0) State.Coins -= B.EmergencyCost;
		pet.EmergenciesUsed++;
		pet.Health = 30;
		pet.Illness = null;
		pet.CollapseRemaining = -1;
		pet[Need.Hunger] = Math.Max(pet[Need.Hunger], 50);
		pet[Need.Thirst] = Math.Max(pet[Need.Thirst], 50);
		Notify("The vet saved {0}.", pet.Name);
		return Outcome.Done(State.Coins < 0 ? $"{pet.Name} is safe. You are {-State.Coins} coins in debt." : $"{pet.Name} is safe.");
	}

	Pet? LivingPet() => Pet is { Dead: false } pet && pet.Stage != LifeStage.Egg ? pet : null;
	static Outcome NoPet() => Outcome.Fail("There is no hatched pet.");
}
