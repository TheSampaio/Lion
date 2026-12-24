namespace Hearthling.Sim;

public sealed record CreateRequest(string Species, string Name, int Coat, int Pattern, int Eyes, int Build, IReadOnlyList<string> Traits);

public sealed partial class Simulation
{
	public const int CoatCount = 8, PatternCount = 4, EyeCount = 6, BuildCount = 3, MaxTraits = 3, MaxName = 12;
	public const double HatchSeconds = 15 * 60;
	static readonly double[] StageStartDays = [0, HatchSeconds / Day, 1, 4, 8];

	// ---- Creation (PET-01..07) --------------------------------------------------------------------

	public Outcome Validate(CreateRequest request)
	{
		if (Catalog.FindSpecies(request.Species) is null) return Outcome.Fail($"Unknown species {request.Species}.");
		string name = request.Name.Trim();
		if (name.Length is 0 or > MaxName || !name.All(c => char.IsAsciiLetterOrDigit(c) || c == ' '))
			return Outcome.Fail("Names use 1 to 12 letters, digits or spaces.");
		if (request.Coat is < 0 or >= CoatCount || request.Pattern is < 0 or >= PatternCount
			|| request.Eyes is < 0 or >= EyeCount || request.Build is < 0 or >= BuildCount)
			return Outcome.Fail("That appearance is out of range.");
		if (request.Traits.Count > MaxTraits) return Outcome.Fail("Choose at most three traits.");
		if (request.Traits.Distinct().Count() != request.Traits.Count) return Outcome.Fail("A trait was chosen twice.");
		foreach (string id in request.Traits)
		{
			if (Catalog.FindTrait(id) is not { } trait) return Outcome.Fail($"Unknown trait {id}.");
			if (trait.Opposes is not null && request.Traits.Contains(trait.Opposes))
				return Outcome.Fail($"{trait.Name} and {Catalog.Trait(trait.Opposes).Name} cannot be combined.");
		}
		return Outcome.Done("");
	}

	/// <summary>Lays a new egg, if the world has no living pet.</summary>
	public Outcome CreatePet(CreateRequest request)
	{
		if (Pet is { Dead: false }) return Outcome.Fail("A pet already lives here.");
		var check = Validate(request);
		if (!check.Ok) return check;
		var species = Catalog.SpeciesOf(request.Species);
		var pet = new Pet
		{
			Name = request.Name.Trim(),
			Species = species.Id,
			Look = new Appearance { Coat = request.Coat, Pattern = request.Pattern, Eyes = request.Eyes, Build = request.Build },
			Traits = [.. request.Traits],
			BornAt = State.Time,
			Stage = LifeStage.Egg,
			BaseLifespanDays = species.LifespanDays * _rng.Range(0.9f, 1.1f),
		};
		Array.Fill(pet.Needs, 100f);
		State.Pet = pet;
		State.RngState = _rng.State;
		Notify("A new egg arrived. {0} will hatch soon.", pet.Name);
		return Outcome.Done($"{pet.Name} is on the way.");
	}

	static readonly string[] Syllables = ["mo", "pip", "lu", "ki", "bo", "ra", "ze", "fen", "tu", "mi", "sol", "ny", "pa", "dor", "wi", "ka"];

	public string RandomName()
	{
		string name = "";
		int parts = 2 + _rng.Next(2);
		for (int i = 0; i < parts; i++) name += Syllables[_rng.Next(Syllables.Length)];
		State.RngState = _rng.State;
		return char.ToUpperInvariant(name[0]) + name[1..Math.Min(name.Length, MaxName)];
	}

	void UpdateEgg(Pet pet)
	{
		if (AgeSeconds < HatchSeconds) return;
		pet.Stage = LifeStage.Baby;
		ChooseTastes(pet);
		Notify("{0} hatched!", pet.Name);
	}

	void ChooseTastes(Pet pet)
	{
		var species = Catalog.SpeciesOf(pet.Species);
		var foods = Catalog.Items.Where(i => i.Category is ItemCategory.Food or ItemCategory.Snack).Select(i => i.Id).ToList();
		for (int pick = 0; pick < 2 && foods.Count > 0; pick++)
		{
			var weights = foods.Select(f => species.Favourites.Contains(f) ? 4.0 : 1.0).ToList();
			int index = _rng.Weighted(weights);
			pet.Likes.Add(foods[index]);
			foods.RemoveAt(index);
		}
		var dislikes = foods.Where(f => !species.Favourites.Contains(f)).ToList();
		if (dislikes.Count == 0) dislikes = foods;
		if (dislikes.Count > 0) pet.Dislikes.Add(dislikes[_rng.Next(dislikes.Count)]);
	}

	// ---- Stages, care and form (LIFE-01..04, LIFE-08) ---------------------------------------------

	public double EffectiveLifespanDays(Pet pet) => pet.BaseLifespanDays * (0.8 + 0.4 * Math.Clamp(pet.Care, 0, 100) / 100);

	public double ElderStartDays(Pet pet) => Math.Max(0.75 * EffectiveLifespanDays(pet), StageStartDays[(int)LifeStage.Adult] + 1);

	public LifeStage StageForAge(Pet pet, double days)
	{
		if (days >= ElderStartDays(pet)) return LifeStage.Elder;
		for (int stage = (int)LifeStage.Adult; stage > 0; stage--)
			if (days >= StageStartDays[stage]) return (LifeStage)stage;
		return LifeStage.Egg;
	}

	void UpdateStage(Pet pet)
	{
		var next = StageForAge(pet, AgeDays);
		if (next <= pet.Stage) return;
		while (pet.Stage < next)
		{
			pet.Stage++;
			if (pet.Stage == LifeStage.Adult)
				pet.Form = pet.Care >= 75 ? Form.Radiant : pet.Care >= 45 ? Form.Plain : Form.Scruffy;
		}
		AddMoodlet(pet, "grew_up", "Grew up", 8, 6);
		Notify(pet.Stage == LifeStage.Adult ? "{0} is an adult now, with a {1} look." : "{0} grew into a {2}.",
			pet.Name, pet.Form.ToString().ToLowerInvariant(), pet.Stage.ToString().ToLowerInvariant());
	}

	void SampleCare(Pet pet)
	{
		float sample = (Mood(pet) + pet.Health) / 2;
		pet.CareSamples++;
		pet.Care += (sample - pet.Care) / pet.CareSamples;
	}

	bool IsReadyToPass(Pet pet) => pet.Stage == LifeStage.Elder && AgeDays >= EffectiveLifespanDays(pet);

	// ---- Death and generations (HLTH-11..13, LIFE-06, LIFE-07) ------------------------------------

	void Die(Pet pet, DeathCause cause)
	{
		pet.Dead = true;
		pet.Cause = cause;
		pet.Current = null;
		pet.Queue.Clear();
		pet.CollapseRemaining = -1;
		State.Memorial.Add(new MemorialEntry
		{
			Name = pet.Name, Species = pet.Species, Form = pet.Form, AgeDays = (float)AgeDays,
			Cause = cause, Care = pet.Care, Generation = State.Generation,
		});
		Notify(cause == DeathCause.OldAge ? "{0} passed away peacefully in its sleep, at {1:0} days old." : "{0} did not survive the neglect. It was {1:0} days old.",
			pet.Name, AgeDays);
	}

	/// <summary>Starts the next generation after a death, carrying half the coins and every owned item.</summary>
	public Outcome StartNewGeneration(CreateRequest request)
	{
		if (Pet is { Dead: false }) return Outcome.Fail("Your pet is still alive.");
		var check = Validate(request);
		if (!check.Ok) return check;
		int carried = Math.Max(0, State.Coins) / 2;
		bool hadPet = Pet is not null;
		State.Pet = null;
		if (hadPet)
		{
			State.Coins = carried;
			State.Generation++;
		}
		return CreatePet(request);
	}
}
