namespace Hearthling.Sim;

public enum DropKind { Treat, Golden, Pebble }

public sealed class Drop
{
	public float X, Y, Speed;
	public DropKind Kind;
	public bool Done;
}

/// <summary>Treat Catch rules (GAME-03): pure, so the screen only feeds time and the move axis.</summary>
public sealed class TreatCatchRound
{
	public const float Length = 45, Interval = 0.6f, CatcherSpeed = 520, Range = 560, CatcherY = -250, TopY = 380, CatchWidth = 70;
	public const int MaxStrikes = 3;

	readonly Rng _rng;
	readonly List<(Drop Drop, float At)> _crossings = [];
	float _spawnTimer;
	public float Time { get; private set; }
	public float CatcherX { get; private set; }
	public int Strikes { get; private set; }
	public int Coins { get; private set; }
	public int Caught { get; private set; }
	public List<Drop> Drops { get; } = [];
	public bool Finished => Time >= Length || Strikes >= MaxStrikes;
	public float Remaining => Math.Max(0, Length - Time);

	public TreatCatchRound(ulong seed) => _rng = new Rng(seed);

	public static int Value(DropKind kind) => kind switch { DropKind.Golden => 5, DropKind.Treat => 1, _ => 0 };

	/// <param name="axis">-1 to 1 from the keys, ignored when a pointer target is given.</param>
	public void Update(float dt, float axis, float? targetX = null)
	{
		if (Finished) return;
		dt = Math.Min(dt, Length - Time);
		Time += dt;
		float startX = CatcherX;
		float PositionAt(float elapsed)
		{
			float step = CatcherSpeed * elapsed;
			float move = targetX is { } target ? Math.Clamp(target - startX, -step, step) : Math.Clamp(axis, -1, 1) * step;
			return Math.Clamp(startX + move, -Range, Range);
		}
		CatcherX = PositionAt(dt);

		_crossings.Clear();
		foreach (var drop in Drops) Fall(drop, dt, 0);
		_spawnTimer += dt;
		while (_spawnTimer >= Interval)
		{
			_spawnTimer -= Interval;
			var kind = _rng.Chance(0.25) ? DropKind.Pebble : _rng.Chance(0.1) ? DropKind.Golden : DropKind.Treat;
			var drop = new Drop { X = _rng.Range(-Range, Range), Y = TopY, Speed = _rng.Range(260, 380), Kind = kind };
			Drops.Add(drop);
			Fall(drop, _spawnTimer, dt - _spawnTimer);
		}

		_crossings.Sort(static (a, b) => a.At.CompareTo(b.At));
		foreach (var (drop, at) in _crossings)
		{
			if (Math.Abs(drop.X - PositionAt(at)) > CatchWidth) continue;
			drop.Done = true;
			if (drop.Kind == DropKind.Pebble)
			{
				if (++Strikes == MaxStrikes) break;
			}
			else { Coins += Value(drop.Kind); Caught++; }
		}
		Drops.RemoveAll(static drop => drop.Done || drop.Y < -380);
	}

	void Fall(Drop drop, float deltaTime, float start)
	{
		float before = drop.Y;
		drop.Y -= drop.Speed * deltaTime;
		if (before > CatcherY && drop.Y <= CatcherY)
			_crossings.Add((drop, start + (before - CatcherY) / drop.Speed));
	}
}

/// <summary>Memory Pairs rules (GAME-04).</summary>
public sealed class MemoryPairsRound
{
	public const int Pairs = 6, Columns = 4, Rows = 3;
	public const float Limit = 60, HideDelay = 0.8f;

	public int[] Cards { get; } = new int[Pairs * 2];
	public bool[] FaceUp { get; } = new bool[Pairs * 2];
	public bool[] Matched { get; } = new bool[Pairs * 2];
	public float Time { get; private set; }
	public int Found { get; private set; }
	public int Flips { get; private set; }
	int _first = -1, _second = -1;
	float _hide;

	public bool Finished => Found == Pairs || Time >= Limit;
	public float Remaining => Math.Max(0, Limit - Time);
	public int Coins => Found * 4 + (Found == Pairs ? (int)Math.Floor(Remaining / 5) : 0);

	public MemoryPairsRound(ulong seed)
	{
		var rng = new Rng(seed);
		for (int i = 0; i < Cards.Length; i++) Cards[i] = i / 2;
		for (int i = Cards.Length - 1; i > 0; i--)
		{
			int j = rng.Next(i + 1);
			(Cards[i], Cards[j]) = (Cards[j], Cards[i]);
		}
	}

	public bool Flip(int index)
	{
		if (Finished || index < 0 || index >= Cards.Length || FaceUp[index] || _second >= 0) return false;
		FaceUp[index] = true;
		Flips++;
		if (_first < 0) { _first = index; return true; }
		_second = index;
		if (Cards[_first] == Cards[_second])
		{
			Matched[_first] = Matched[_second] = true;
			Found++;
			_first = _second = -1;
		}
		else _hide = HideDelay;
		return true;
	}

	public void Update(float dt)
	{
		if (Finished) return;
		Time = Math.Min(Limit, Time + dt);
		if (_second < 0) return;
		_hide -= dt;
		if (_hide > 0) return;
		FaceUp[_first] = FaceUp[_second] = false;
		_first = _second = -1;
	}
}
