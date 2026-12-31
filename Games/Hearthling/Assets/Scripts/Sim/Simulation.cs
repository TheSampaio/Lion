namespace Hearthling.Sim;

/// <summary>
/// The whole game rules over one <see cref="GameState"/>. Presentation reads state and calls commands;
/// only <see cref="Advance"/> and commands change it.
/// </summary>
public sealed partial class Simulation
{
	public const double Hour = 3600, Day = 86400, MaxStep = 60;
	const int MaxLog = 80;

	public Catalog Catalog { get; }
	public GameState State { get; }
	public Pet? Pet => State.Pet;
	public Home Home => State.Home;
	BalanceDef B => Catalog.Balance;
	readonly Rng _rng;
	bool _offline;

	public Simulation(Catalog catalog, GameState state)
	{
		Catalog = catalog;
		State = state;
		_rng = new Rng(state.RngState);
	}

	/// <summary>A fresh world with starter house, furniture and supplies, and no pet yet.</summary>
	public static GameState NewGame(Catalog catalog, ulong seed, double clockOriginSeconds)
	{
		var state = new GameState
		{
			RngState = new Rng(seed).State,
			ClockOrigin = ((clockOriginSeconds % Day) + Day) % Day,
			Coins = catalog.Balance.StartingCoins,
		};
		var home = state.Home;
		home.House = catalog.Houses.First(h => h.Starter).Id;
		home.Owned.Add(home.House);
		foreach (var item in catalog.Items.Where(i => i.Starter))
		{
			home.Owned.Add(item.Id);
			home.Placed.Add(item.Id);
		}
		foreach (var item in catalog.Items.Where(i => i.StarterUnits > 0))
			home.Stock[item.Id] = item.StarterUnits;
		home.Stock["kibble"] = 6;
		home.Stock["spring_water"] = 2;
		home.Bowl.AddRange(Enumerable.Repeat("kibble", 3));
		home.Water = catalog.Item("water_bowl").Capacity;
		return state;
	}

	// ---- Time -------------------------------------------------------------------------------------

	public double TimeOfDay => (State.ClockOrigin + State.Time) % Day;
	public long DayIndex => (long)Math.Floor((State.ClockOrigin + State.Time) / Day);
	public bool IsNight
	{
		get
		{
			double hour = TimeOfDay / Hour;
			return hour >= B.NightStartHour || hour < B.NightEndHour;
		}
	}
	public double AgeSeconds => Pet is null ? 0 : State.Time - Pet.BornAt;
	public double AgeDays => AgeSeconds / Day;
	public WeatherDef Weather => Catalog.WeatherOf(State.Weather);

	/// <summary>Pet seconds for a real interval (TIME-01).</summary>
	public static double PetSeconds(double realSeconds, float pace, double scaleOverride)
	{
		double seconds = realSeconds * pace * scaleOverride;
		return double.IsFinite(seconds) && realSeconds > 0 && pace > 0 && scaleOverride > 0 ? seconds : 0;
	}

	/// <summary>Advances pet time in steps of at most a minute (TIME-02).</summary>
	public void Advance(double seconds, bool offline = false)
	{
		if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
		_offline = offline;
		try
		{
			while (seconds > 1e-9)
			{
				double dt = Math.Min(seconds, MaxStep);
				// A step never crosses more than one hour boundary, so hourly events stay exact.
				double clock = State.ClockOrigin + State.Time;
				double toBoundary = (Math.Floor(clock / Hour) + 1) * Hour - clock;
				if (toBoundary > 1e-9) dt = Math.Min(dt, toBoundary);
				Step(dt);
				seconds -= dt;
			}
		}
		finally
		{
			_offline = false;
			State.RngState = _rng.State;
		}
	}

	/// <summary>Simulates time spent with the game closed and reports what happened (TIME-03).</summary>
	public AwaySummary CatchUp(double realSeconds)
	{
		double max = B.MaxOfflineDays * Day;
		double seconds = Math.Clamp(PetSeconds(realSeconds, State.Pace, 1), 0, max);
		var before = State.Stats.Copy();
		Advance(seconds, offline: true);
		var after = State.Stats;
		return new AwaySummary(seconds, after.Meals - before.Meals, after.Drinks - before.Drinks,
			after.Accidents - before.Accidents, after.Illnesses - before.Illnesses,
			after.ToysBroken - before.ToysBroken, Signals());
	}

	void Step(double dt)
	{
		double clockBefore = State.ClockOrigin + State.Time;
		State.Time += dt;
		var pet = Pet;
		if (pet is not null && !pet.Dead)
		{
			if (pet.Stage == LifeStage.Egg)
				UpdateEgg(pet);
			else
				UpdateLiving(pet, dt);
		}
		Boundaries(clockBefore, State.ClockOrigin + State.Time);
		if (pet is not null && !pet.Dead && pet.Stage != LifeStage.Egg && pet.Current is null)
			ChooseNext(pet);
	}

	void UpdateLiving(Pet pet, double dt)
	{
		float hours = (float)(dt / Hour);
		DecayNeeds(pet, hours);
		ProgressActivity(pet, dt);
		UpdateComfort(pet, hours);
		UpdateMoodlets(pet, dt);
		UpdateIllness(pet, hours);
		UpdateHealth(pet, hours, dt);
		if (pet.Dead) return;
		Thresholds(pet);
		UpdateStage(pet);
		if (pet.Asleep && IsReadyToPass(pet))
			Die(pet, DeathCause.OldAge);
	}

	void Boundaries(double clockBefore, double clockAfter)
	{
		long hourBefore = (long)Math.Floor(clockBefore / Hour), hourAfter = (long)Math.Floor(clockAfter / Hour);
		for (long hour = hourBefore + 1; hour <= hourAfter; hour++)
		{
			State.Stats.HourTicks++;
			if (Pet is { Dead: false } pet && pet.Stage != LifeStage.Egg)
			{
				RollIllness(pet);
				SampleCare(pet);
			}
			if (hour % 24 == 0)
			{
				State.Stats.DayTicks++;
				RollWeather();
			}
		}
	}

	void RollWeather()
	{
		var weights = Catalog.Weather.Select(w => (double)w.Weight).ToList();
		int index = _rng.Weighted(weights);
		if (index >= 0) State.Weather = Catalog.Weather[index].Id;
	}

	// ---- Needs (NEED-01..05, NEED-09) -------------------------------------------------------------

	/// <summary>The combined multiplier on each need's drop rate.</summary>
	public float[] NeedMultipliers(Pet pet)
	{
		var result = new float[Needs.Count];
		var species = Catalog.SpeciesOf(pet.Species);
		var stage = Catalog.Stage(pet.Stage);
		var illness = pet.Illness is null ? null : Catalog.Illness(pet.Illness.Id);
		var weather = Weather;
		for (int i = 0; i < Needs.Count; i++)
		{
			float m = species.NeedScale[i] * stage.NeedScale[i] * weather.NeedScale[i];
			foreach (string trait in pet.Traits) m *= Catalog.Trait(trait).NeedScale[i];
			if (illness is not null) m *= illness.NeedScale[i];
			result[i] = m;
		}
		if (WeightOf(pet) is WeightClass.Overweight or WeightClass.Obese) result[(int)Need.Energy] *= 1.2f;
		return result;
	}

	void DecayNeeds(Pet pet, float hours)
	{
		var multipliers = NeedMultipliers(pet);
		bool asleep = pet.Asleep;
		bool working = pet.Away;
		for (int i = 0; i < Needs.Count; i++)
		{
			var need = (Need)i;
			if (need == Need.Comfort) continue;
			float rate = B.Base[i] * multipliers[i];
			if (need == Need.Energy)
			{
				if (asleep)
					pet[need] += B.SleepEnergyPerHour * pet.Current!.RestQuality * hours;
				else
					SpendEnergy(pet, rate * hours);
				continue;
			}
			if (asleep && need is Need.Hunger or Need.Thirst or Need.Bladder or Need.Fun or Need.Social) rate *= 0.5f;
			if (working && need == Need.Fun) rate *= 1.5f;
			pet[need] -= rate * hours;
		}
	}

	void SpendEnergy(Pet pet, float amount)
	{
		float spent = Math.Min(amount, pet[Need.Energy]);
		pet[Need.Energy] -= amount;
		float burn = pet.Traits.Aggregate(1f, (m, t) => m * Catalog.Trait(t).WeightBurn);
		pet.Weight = Math.Max(0.5f, pet.Weight - spent * B.WeightPerEnergy * burn);
	}

	void GainWeight(Pet pet, float amount)
	{
		float gain = pet.Traits.Aggregate(1f, (m, t) => m * Catalog.Trait(t).WeightGain);
		pet.Weight = Math.Min(2.5f, pet.Weight + amount * gain);
	}

	public static WeightClass WeightOf(Pet pet) => pet.Weight switch
	{
		< 0.85f => WeightClass.Underweight,
		> 1.4f => WeightClass.Obese,
		> 1.2f => WeightClass.Overweight,
		_ => WeightClass.Healthy,
	};

	/// <summary>Where comfort is heading: house, furniture, clothing against the weather, illness (NEED-04).</summary>
	public float ComfortTarget(Pet pet)
	{
		float target = Catalog.House(Home.House).Comfort;
		foreach (string id in Home.Placed) target += Catalog.Item(id).Comfort;
		foreach (string id in pet.Equipped.Values) target += Catalog.Item(id).Comfort;
		target += WeatherComfort(pet);
		if (pet.Illness is not null) target += Catalog.Illness(pet.Illness.Id).Comfort;
		return Math.Clamp(target, 0, 100);
	}

	float WeatherComfort(Pet pet)
	{
		var weather = Weather;
		float value = weather.Comfort;
		if (weather.Id == "cold") value *= Catalog.SpeciesOf(pet.Species).ColdComfortScale;
		if (weather.Tag is not null && IsProtected(pet, weather.Tag) && value < 0)
			value = Math.Min(0, value + 15);
		return value;
	}

	/// <summary>Whether clothing or furniture answers a weather tag such as "warm" or "rain".</summary>
	public bool IsProtected(Pet pet, string tag) =>
		pet.Equipped.Values.Any(id => Catalog.Item(id).Tag == tag) || Home.Placed.Any(id => Catalog.Item(id).Tag == tag);

	void UpdateComfort(Pet pet, float hours)
	{
		float target = ComfortTarget(pet);
		float current = pet[Need.Comfort];
		float step = B.ComfortPerHour * hours;
		if (target < current)
		{
			float scale = Catalog.SpeciesOf(pet.Species).NeedScale[(int)Need.Comfort];
			foreach (string trait in pet.Traits) scale *= Catalog.Trait(trait).NeedScale[(int)Need.Comfort];
			pet[Need.Comfort] = Math.Max(target, current - step * scale);
		}
		else
			pet[Need.Comfort] = Math.Min(target, current + step);
	}

	// ---- Mood (NEED-06..08) -----------------------------------------------------------------------

	public float Mood(Pet pet)
	{
		if (pet.Stage == LifeStage.Egg) return 100;
		float sum = 0, weight = 0;
		for (int i = 0; i < Needs.Count; i++)
		{
			sum += pet.Needs[i] * B.Weights[i];
			weight += B.Weights[i];
		}
		float mood = sum / weight;
		foreach (var moodlet in pet.Moodlets) mood += moodlet.Value;
		foreach (var moodlet in ConditionMoodlets(pet)) mood += moodlet.Value;
		mood += pet.Form switch { Form.Radiant => 10, Form.Scruffy => -10, _ => 0 };
		if (pet.Illness is not null) mood -= 10 + Catalog.Illness(pet.Illness.Id).MoodPenalty;
		return Math.Clamp(mood, 0, 100);
	}

	public static MoodBand BandOf(float mood) => mood switch
	{
		>= 80 => MoodBand.Elated,
		>= 60 => MoodBand.Happy,
		>= 40 => MoodBand.Fine,
		>= 20 => MoodBand.Sad,
		_ => MoodBand.Miserable,
	};

	/// <summary>Moodlets that last exactly as long as their condition (NEED-08).</summary>
	public List<Moodlet> ConditionMoodlets(Pet pet)
	{
		var list = new List<Moodlet>();
		void Add(string id, string name, float value) => list.Add(new Moodlet { Id = id, Name = name, Value = value * MoodletScale(pet), Remaining = -1 });
		if (pet[Need.Hygiene] < 25 && !pet.Has("sloppy")) Add("dirty", "Dirty fur", -8);
		if (pet.Has("neat") && Home.Mess > 0) Add("messy_home", "Messy home", -10);
		if (pet[Need.Hunger] < 20) Add("hungry", "Hungry", -10);
		if (pet[Need.Social] < 20) Add("lonely", "Lonely", -8);
		if (pet[Need.Comfort] > 80) Add("cosy", "Cosy", 6);
		return list;
	}

	public float MoodletScale(Pet pet)
	{
		float scale = Catalog.Stage(pet.Stage).MoodletScale;
		foreach (string trait in pet.Traits) scale *= Catalog.Trait(trait).MoodletScale;
		return scale;
	}

	public void AddMoodlet(Pet pet, string id, string name, float value, double hours)
	{
		float scaled = value * MoodletScale(pet);
		var existing = pet.Moodlets.Find(m => m.Id == id);
		if (existing is not null)
		{
			existing.Remaining = hours * Hour;
			existing.Value = scaled;
			return;
		}
		pet.Moodlets.Add(new Moodlet { Id = id, Name = name, Value = scaled, Remaining = hours * Hour });
	}

	static void UpdateMoodlets(Pet pet, double dt)
	{
		foreach (var moodlet in pet.Moodlets) moodlet.Remaining -= dt;
		pet.Moodlets.RemoveAll(m => m.Remaining <= 0);
	}

	// ---- Thresholds (AUTO-07, AUTO-08) ------------------------------------------------------------

	void Thresholds(Pet pet)
	{
		if (pet[Need.Energy] <= 0 && !pet.Asleep && !pet.Away)
		{
			StartActivity(pet, "nap_floor", commanded: false);
			Notify("{0} fell asleep where it stood.", pet.Name);
		}
		if (pet[Need.Bladder] <= 0)
		{
			Home.Mess++;
			pet[Need.Hygiene] -= 20;
			pet[Need.Bladder] = 100;
			AddMoodlet(pet, "embarrassed", "Embarrassed", -6, 2);
			State.Stats.Accidents++;
			Notify("{0} had an accident. The house needs cleaning.", pet.Name);
		}
	}

	// ---- Events -----------------------------------------------------------------------------------

	internal void Notify(string format, params object[] values)
	{
		string text = string.Format(format, values);
		State.Log.Add(new LogEntry { Time = State.Time, Text = text });
		if (State.Log.Count > MaxLog) State.Log.RemoveRange(0, State.Log.Count - MaxLog);
		State.Notice = text;
		State.NoticeSerial++;
	}
}
