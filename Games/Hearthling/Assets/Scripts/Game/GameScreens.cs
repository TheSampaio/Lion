using System.Numerics;
using Hearthling.Sim;
using Lion.Engine;

namespace Hearthling;

public sealed class GamesScreen : Screen
{
	public override string Name => "Games";

	public override void Build()
	{
		NavBar();
		Title("Games and work");
		var check = Sim.CanPlayMinigame();
		Ui.Text(check.Ok ? "Playing costs energy and earns coins, fun and friendship." : check.Message, 0, 210, 16, check.Ok ? Palette.Dim : Palette.Warn);
		Entry("Treat Catch", "Catch treats, dodge pebbles. 45 seconds.", "treat_catch", 140, () => new TreatCatchScreen(), check.Ok);
		Entry("Memory Pairs", "Find the six pairs within a minute.", "memory_pairs", 50, () => new MemoryPairsScreen(), check.Ok);
		var work = Sim.CanWork();
		var b = Sim.Catalog.Balance;
		Ui.Box(0, -60, 900, 70, Palette.Panel, -5);
		Ui.Text($"Part-time job: {b.WorkHours:0} h for {b.WorkPay} coins. Adults, once a day.", -420, -66, 15, Palette.Ink, centered: false);
		Ui.Button("WORK", 360, -60, 140, 40, () => App.Act(Sim.StartWork()), Keys.Letter('J'), 16).Enabled = work.Ok;
		if (!work.Ok) Ui.Text(work.Message, 0, -110, 14, Palette.Dim);
	}

	void Entry(string title, string blurb, string id, float y, Func<Screen> make, bool enabled)
	{
		Ui.Box(0, y, 900, 70, Palette.Panel, -5);
		Ui.Text(title, -420, y + 4, 20, Palette.Accent, centered: false);
		Ui.Text($"{blurb}  Best {Sim.State.Best.GetValueOrDefault(id)}", -420, y - 22, 14, Palette.Dim, centered: false);
		Ui.Button("PLAY", 360, y, 140, 40, () => App.Show(make()), 0, 16).Enabled = enabled;
	}
}

/// <summary>Plays a minigame round and pays it out through the simulation (GAME-02).</summary>
public abstract class MinigameScreen : Screen
{
	protected abstract string Game { get; }
	protected bool Done;
	protected ulong Seed => (ulong)(Sim.State.Time * 1000) ^ ((ulong)Sim.State.Generation << 40) ^ 0xA5A5;

	protected void Finish(int coins, int score)
	{
		if (Done) return;
		Done = true;
		var result = Sim.FinishMinigame(Game, coins, score);
		App.Show(new GamesScreen());
		App.Act(result);
	}
}

public sealed class TreatCatchScreen : MinigameScreen
{
	public override string Name => "TreatCatch";
	protected override string Game => "treat_catch";
	TreatCatchRound _round = null!;
	readonly List<SpriteRenderer> _drops = [];
	SpriteRenderer _catcher = null!;
	Label _hud = null!;
	Vector2 _lastPointer;

	public override void Build()
	{
		_round = new TreatCatchRound(Seed);
		Ui.Box(0, 0, 1240, 620, new Vector3(0.10f, 0.14f, 0.22f), -20);
		Ui.Box(0, TreatCatchRound.CatcherY - 40, 1240, 30, new Vector3(0.25f, 0.20f, 0.18f), -19);
		_hud = Ui.Text("", 0, 300, 20, Palette.Ink);
		Ui.Text("Left/Right or the pointer. Escape quits without pay.", 0, -320, 14, Palette.Dim);
		Ui.Button("QUIT ESC", 540, 300, 140, 34, () => App.Show(new GamesScreen()), Keys.Escape, 14);
		_catcher = Ui.Box(0, TreatCatchRound.CatcherY, TreatCatchRound.CatchWidth * 2, 26, Palette.Accent, 5);
		for (int i = 0; i < 40; i++) _drops.Add(Ui.Box(0, -1000, 30, 30, Palette.Good, 6, "Art/Circle.png"));
		_lastPointer = Ui.Pointer;
	}

	public override void Tick(float dt)
	{
		if (Done) return;
		float axis = (Input.GetKey(Keys.Right) || Input.GetKey(Keys.Letter('D')) ? 1 : 0) - (Input.GetKey(Keys.Left) || Input.GetKey(Keys.Letter('A')) ? 1 : 0);
		var pointer = Ui.Pointer;
		float? target = axis == 0 && Vector2.Distance(pointer, _lastPointer) > 0.5f ? pointer.X : null;
		if (target is null && axis == 0 && Input.GetMouseButton(0)) target = pointer.X;
		_lastPointer = pointer;
		_round.Update(Math.Min(dt, 0.1f), axis, target);

		_catcher.Entity.Transform.Position = new Vector2(_round.CatcherX, TreatCatchRound.CatcherY);
		int shown = 0;
		foreach (var drop in _round.Drops)
		{
			if (drop.Done || shown >= _drops.Count) continue;
			var sprite = _drops[shown++];
			sprite.Entity.Transform.Position = new Vector2(drop.X, drop.Y);
			sprite.SetColor(drop.Kind switch { DropKind.Pebble => new Vector3(0.5f, 0.5f, 0.55f), DropKind.Golden => Palette.Warn, _ => Palette.Good });
		}
		for (int i = shown; i < _drops.Count; i++) _drops[i].Entity.Transform.Position = new Vector2(0, -1000);
		_hud.Set($"Time {_round.Remaining:0}  Coins {_round.Coins}  Strikes {_round.Strikes}/{TreatCatchRound.MaxStrikes}");
		if (_round.Finished) Finish(_round.Coins, _round.Coins);
	}
}

public sealed class MemoryPairsScreen : MinigameScreen
{
	public override string Name => "MemoryPairs";
	protected override string Game => "memory_pairs";
	static readonly string[] Symbols = ["A", "B", "C", "D", "E", "F"];
	static readonly Vector3[] Colors = [new(0.95f, 0.45f, 0.40f), new(0.45f, 0.75f, 0.95f), new(0.55f, 0.90f, 0.50f), new(0.95f, 0.80f, 0.35f), new(0.75f, 0.55f, 0.95f), new(0.95f, 0.60f, 0.85f)];
	MemoryPairsRound _round = null!;
	readonly UiButton[] _cards = new UiButton[MemoryPairsRound.Pairs * 2];
	Label _hud = null!;
	float _endDelay = 1;

	public override void Build()
	{
		_round = new MemoryPairsRound(Seed);
		_hud = Ui.Text("", 0, 290, 20);
		Ui.Button("QUIT ESC", 540, 300, 140, 34, () => App.Show(new GamesScreen()), Keys.Escape, 14);
		for (int i = 0; i < _cards.Length; i++)
		{
			int index = i;
			float x = -330 + (i % MemoryPairsRound.Columns) * 220, y = 150 - (i / MemoryPairsRound.Columns) * 170;
			_cards[i] = Ui.Button("?", x, y, 180, 140, () => _round.Flip(index), 0, 40);
		}
	}

	public override void Tick(float dt)
	{
		if (Done) return;
		_round.Update(dt);
		for (int i = 0; i < _cards.Length; i++)
		{
			bool up = _round.FaceUp[i] || _round.Matched[i];
			_cards[i].Text.Set(up ? Symbols[_round.Cards[i]] : "?");
			_cards[i].Toggled = _round.Matched[i];
			_cards[i].Back.SetColor(up ? Colors[_round.Cards[i]] * (_round.Matched[i] ? 0.7f : 1f) : Palette.Button);
			_cards[i].Enabled = !up;
		}
		_hud.Set($"Time {_round.Remaining:0}  Pairs {_round.Found}/{MemoryPairsRound.Pairs}  Coins {_round.Coins}");
		if (_round.Finished && (_endDelay -= dt) <= 0) Finish(_round.Coins, _round.Coins);
	}
}
