using System.Numerics;
using Hearthling.Sim;
using Lion.Engine;

namespace Hearthling;

public sealed class GamesScreen : Screen
{
	public override string Name => "Games";
	Label _playStatus = null!, _workStatus = null!;
	Outcome _play, _work;
	float _statusTimer;

	public override void Build()
	{
		NavBar();
		Title("Games and work");
		_playStatus = Ui.Text("", 0, 210, 16);
		Entry("Treat Catch", "Catch treats, dodge pebbles. 45 seconds.", "treat_catch", 140, () => new TreatCatchScreen());
		Entry("Memory Pairs", "Find the six pairs within a minute.", "memory_pairs", 50, () => new MemoryPairsScreen());
		var b = Sim.Catalog.Balance;
		Ui.Box(0, -60, 900, 70, Palette.Panel, -5);
		Ui.Text($"Part-time job: {b.WorkHours:0} h for {b.WorkPay} coins. Adults, once a day.", -420, -66, 15, Palette.Ink, centered: false);
		Ui.Button("WORK", 360, -60, 140, 40, () => App.Act(Sim.StartWork()), Keys.Letter('J'), 16);
		_workStatus = Ui.Text("", 0, -110, 14, Palette.Dim);
		_play = _work = default;
		_statusTimer = 0;
		Tick(0);
	}

	public override void Tick(float dt)
	{
		_statusTimer -= dt;
		if (_statusTimer > 0) return;
		_statusTimer = 0.2f;
		var play = Sim.CanPlayMinigame();
		if (play != _play)
		{
			_play = play;
			_playStatus.Set(play.Ok ? "Playing costs energy and earns coins, fun and friendship." : play.Message);
			_playStatus.Color(play.Ok ? Palette.Dim : Palette.Warn);
		}
		var work = Sim.CanWork();
		if (work != _work)
		{
			_work = work;
			_workStatus.Set(work.Ok ? "" : work.Message);
		}
	}

	void Entry(string title, string blurb, string id, float y, Func<Screen> make)
	{
		Ui.Box(0, y, 900, 70, Palette.Panel, -5);
		Ui.Text(title, -420, y + 4, 20, Palette.Accent, centered: false);
		Ui.Text($"{blurb}  Best {Sim.State.Best.GetValueOrDefault(id)}", -420, y - 22, 14, Palette.Dim, centered: false);
		Ui.Button("PLAY", 360, y, 140, 40, () =>
		{
			var check = Sim.CanPlayMinigame();
			if (check.Ok) App.Show(make());
			else App.ShowToast(check.Message, false);
		}, 0, 16);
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
	float? _pointerTarget;

	public override void Build()
	{
		_round = new TreatCatchRound(Seed);
		Ui.Image(Art.Scene(Backdrop.Orchard), 0, -16, 1280, 620, -20, new(0.69f, 0.68f, 0.76f));
		Ui.Box(0, 300, 1280, 44, Palette.PanelDark, -10);
		Ui.Box(0, -312, 1280, 34, Palette.PanelDark, -10);
		_hud = Ui.Text("", 0, 300, 20, Palette.Ink);
		Ui.Text("Left/Right or the pointer. Escape quits without pay.", 0, -320, 14, Palette.Dim);
		Ui.Button("QUIT ESC", 540, 300, 140, 34, () => App.Show(new GamesScreen()), Keys.Escape, 14);
		_catcher = Ui.Image(Art.Hud(Icon.Basket), 0, TreatCatchRound.CatcherY, TreatCatchRound.CatchWidth * 2, 55, 5);
		for (int i = 0; i < 40; i++) _drops.Add(Ui.Image(Art.Hud(Icon.Treat), 0, -1000, 32, 32, 6));
		_lastPointer = Ui.Pointer;
	}

	public override void Tick(float dt)
	{
		if (Done) return;
		float axis = (Input.GetKey(Keys.Right) || Input.GetKey(Keys.Letter('D')) ? 1 : 0) - (Input.GetKey(Keys.Left) || Input.GetKey(Keys.Letter('A')) ? 1 : 0);
		var pointer = Ui.Pointer;
		if (axis != 0)
		{
			_lastPointer = pointer;
			_pointerTarget = null;
		}
		else if (Vector2.DistanceSquared(pointer, _lastPointer) > 0.25f || Input.GetMouseButton(0))
		{
			_lastPointer = pointer;
			_pointerTarget = pointer.X;
		}
		_round.Update(Math.Min(dt, 0.1f), axis, _pointerTarget);

		_catcher.Entity.Transform.Position = new Vector2(_round.CatcherX, TreatCatchRound.CatcherY);
		int shown = 0;
		foreach (var drop in _round.Drops)
		{
			if (drop.Done || shown >= _drops.Count) continue;
			var sprite = _drops[shown++];
			sprite.Entity.Transform.Position = new Vector2(drop.X, drop.Y);
			Art.Hud(drop.Kind == DropKind.Pebble ? Icon.Pebble : Icon.Treat).Apply(sprite, new(32));
			sprite.SetColor(drop.Kind == DropKind.Golden ? Palette.Warn : Vector3.One);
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
	static readonly Icon[] Symbols = [Icon.Hunger, Icon.Thirst, Icon.Energy, Icon.Hygiene, Icon.Fun, Icon.Mood];
	MemoryPairsRound _round = null!;
	readonly UiButton[] _cards = new UiButton[MemoryPairsRound.Pairs * 2];
	readonly SpriteRenderer[] _faces = new SpriteRenderer[MemoryPairsRound.Pairs * 2];
	readonly float[] _flip = new float[MemoryPairsRound.Pairs * 2];
	Label _hud = null!;
	float _endDelay = 1;

	public override void Build()
	{
		_round = new MemoryPairsRound(Seed);
		Ui.Image(Art.Scene(Backdrop.CraftRoom), 0, -16, 1280, 620, -20, new(0.54f, 0.49f, 0.60f));
		Ui.Box(0, 300, 1280, 44, Palette.PanelDark, -10);
		_hud = Ui.Text("", 0, 290, 20);
		Ui.Button("QUIT ESC", 540, 300, 140, 34, () => App.Show(new GamesScreen()), Keys.Escape, 14);
		for (int i = 0; i < _cards.Length; i++)
		{
			int index = i;
			float x = -330 + (i % MemoryPairsRound.Columns) * 220, y = 150 - (i / MemoryPairsRound.Columns) * 170;
			_cards[i] = Ui.Button("", x, y, 180, 140, () => _round.Flip(index));
			_faces[i] = Ui.Image(Art.Hud(Icon.Card), x, y, 106, 106, 13);
		}
	}

	public override void Tick(float dt)
	{
		if (Done) return;
		_round.Update(dt);
		for (int i = 0; i < _cards.Length; i++)
		{
			bool up = _round.FaceUp[i] || _round.Matched[i];
			_cards[i].Toggled = _round.Matched[i];
			_cards[i].Enabled = !up;
			float target = up ? 1 : 0;
			if (_flip[i] == target) continue;
			float previous = _flip[i];
			_flip[i] = float.Lerp(previous, target, Art.Blend(17, dt));
			if (Math.Abs(_flip[i] - target) < 0.003f) _flip[i] = target;
			bool showFace = _flip[i] >= 0.5f;
			if (showFace != (previous >= 0.5f))
				Art.Hud(showFace ? Symbols[_round.Cards[i]] : Icon.Card).Apply(_faces[i], new(106));
			var scale = new Vector2(0.08f + 0.92f * MathF.Abs(MathF.Cos(MathF.PI * _flip[i])), 1);
			_cards[i].Back.Entity.Transform.Scale = scale;
			_faces[i].Entity.Transform.Scale = scale;
		}
		_hud.Set($"Time {_round.Remaining:0}  Pairs {_round.Found}/{MemoryPairsRound.Pairs}  Coins {_round.Coins}");
		if (_round.Finished && (_endDelay -= dt) <= 0) Finish(_round.Coins, _round.Coins);
	}
}
