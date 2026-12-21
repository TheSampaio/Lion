using System.Numerics;
using System.Text.Json;
using Lion.Engine;

namespace LionArcade;

public abstract class ArcadeGame : Behaviour
{
	private const string ScenePath = "Scenes/Arcade.lnscene";
	private const int OverlayOrder = 200;
	private static int? _restartMode;
	private static bool _sessionMuted;
	private readonly string? _report = Environment.GetEnvironmentVariable("LION_ARCADE_REPORT");
	private readonly InputAction[] _controls = new InputAction[8];
	private readonly TextRenderer[] _status = new TextRenderer[3];
	private readonly TextRenderer[] _choices = new TextRenderer[3];
	private InputAction _confirm, _back, _pause, _previous, _next, _mute;
	private TextRenderer _title = null!, _subtitle = null!, _footer = null!, _prompt = null!;
	private Entity _overlay;
	private AudioPlayer _music = null!;
	private AudioMixer _audio = null!;
	private bool _muted;
	private int _selection, _peakEntities, _oneShots;
	private float _sampleTime, _peakFrame, _frameAtPeak;
	private string _screen = "Menu";
	private string _result = "";
	private bool _loaded;
	protected abstract string Title { get; }
	protected abstract string Subtitle { get; }
	protected abstract string Controls { get; }
	protected abstract string Brief { get; }
	protected abstract string[] Modes { get; }
	protected abstract Vector3 Accent { get; }
	protected virtual Vector3 Secondary => new(0.45f, 0.85f, 1);
	protected static Vector3 Paper => new(0.94f, 0.97f, 1);
	protected static Vector3 Dim => new(0.58f, 0.69f, 0.79f);
	protected Scene World { get; private set; }
	protected int Mode { get; private set; }
	protected bool Playing => _screen == "Play";
	public sealed override bool UpdatesWhenPaused => true;

	public sealed override void OnAwake()
	{
		World = Entity.Scene;
		_audio = World.Audio;
		if (!Application.IsEditor)
		{
			Window.Title = Title;
			Window.BackgroundColor = new(0.02f, 0.03f, 0.06f);
			Window.ShowFrameStats = false;
			Window.SetResizable(true);
			Window.SetIcon("Art/Badge.png");
		}
		_confirm = Input.Action("Confirm"); _back = Input.Action("Back"); _pause = Input.Action("Pause");
		_previous = Input.Action("Previous"); _next = Input.Action("Next"); _mute = Input.Action("Mute");
		string[] names = ["Left", "Right", "Up", "Down", "AltLeft", "AltRight", "AltUp", "AltDown"];
		for (int i = 0; i < names.Length; i++) _controls[i] = Input.Action(names[i]);
		Sprite("Backdrop", "Art/Backdrop.png", Vector2.Zero, new(1280, 720), -100);
		_music = World.CreateEntity("Soundtrack").AddComponent<AudioPlayer>(audio =>
		{
			audio.ClipPath = "Audio/Score.wav";
			audio.Bus = AudioBus.Music;
			audio.IsLooping = true;
			audio.Volume = 0.32f;
		});
		_muted = _sessionMuted;
		if (!_muted) _music.Play();

		_status[0] = Label("HUD left", "", -396, 306, 20, Accent);
		_status[1] = Label("HUD center", "", 0, 306, 20, Paper);
		_status[2] = Label("HUD right", "", 396, 306, 20, Secondary);
		_prompt = Label("Play instructions", "", 0, -320, 16, Dim);
		_overlay = World.CreateEntity("Menu overlay");
		Overlay(Rect("Panel shadow", 6, -5, 712, 514, new(0.022f, 0.027f, 0.045f), OverlayOrder).Entity);
		Overlay(Rect("Panel", 0, 0, 700, 502, new(0.047f, 0.067f, 0.105f), OverlayOrder + 1).Entity);
		Overlay(Rect("Panel edge", 0, 250, 700, 3, Accent, OverlayOrder + 2).Entity);
		Overlay(Sprite("Game badge", "Art/Badge.png", new(0, 186), new(80), OverlayOrder + 3).Entity);
		_title = Label("Title", Title.ToUpperInvariant(), 0, 113, 47, Paper);
		_subtitle = Label("Subtitle", Subtitle, 0, 67, 17, Accent);
		Overlay(_title); Overlay(_subtitle);
		for (int i = 0; i < _choices.Length; i++)
		{
			_choices[i] = Label($"Choice {i + 1}", "", 0, 7 - 49 * i, 21, Paper);
			Overlay(_choices[i]);
		}
		_footer = Label("Menu controls", "", 0, -177, 15, Dim);
		Overlay(_footer);
		if (_restartMode is int last)
		{
			_restartMode = null;
			Start(last);
		}
		else if (ContinueMode is int resumed) Start(resumed);
		else RefreshMenu();
	}

	protected virtual int? ContinueMode => null;

	private void Overlay(Entity entity) => entity.SetParent(_overlay, false);
	private void Overlay(TextRenderer label)
	{
		label.SetField("Order", OverlayOrder + 4);
		Overlay(label.Entity);
	}
	protected float Axis(int negative, int positive) => _controls[positive].Strength - _controls[negative].Strength;
	protected bool Press(int index) => _controls[index].WasPressed;
	protected float Held(int index) => _controls[index].Strength;
	protected bool Fire => Input.GetKey(32);
	protected bool AltFire => Input.GetKey(257) || Input.GetKey(335);
	protected bool Serve => _confirm.WasPressed || Input.GetKeyTap(32);
	protected void Status(int slot, string text) => _status[slot].Text = text;
	protected void Prompt(string text) => _prompt.Text = text;
	protected void Sound(string cue, float volume = 0.72f, float pitch = 1)
	{
		if (!_muted && _audio.Play("Audio/" + cue + ".wav", volume, pitch) != 0) _oneShots++;
	}

	private void Start(int mode)
	{
		Mode = mode;
		_loaded = true;
		SetScreen("Play");
		_overlay.SetEnabled(false);
		Prompt(Controls + "   P PAUSE");
		Build();
		Sound("Start");
	}

	private void SetScreen(string screen)
	{
		_screen = screen;
		_selection = 0;
		_sampleTime = 1;
	}

	private void RefreshMenu()
	{
		string[] entries;
		switch (_screen)
		{
			case "Pause":
				_title.Text = "PAUSED";
				_subtitle.Text = Title.ToUpperInvariant();
				entries = ["RESUME", "RESTART", "TITLE SCREEN"];
				break;
			case "Result":
				_title.Text = _result;
				_subtitle.Text = Title.ToUpperInvariant();
				entries = ["PLAY AGAIN", "TITLE SCREEN"];
				break;
			default:
				_title.Text = Title.ToUpperInvariant();
				_subtitle.Text = Subtitle;
				entries = Modes;
				break;
		}
		_selection = (_selection + entries.Length) % entries.Length;
		for (int i = 0; i < _choices.Length; i++)
		{
			bool valid = i < entries.Length;
			_choices[i].Entity.SetEnabled(valid);
			if (!valid) continue;
			_choices[i].Text = i == _selection ? ">  " + entries[i] + "  <" : entries[i];
			_choices[i].SetField("Color", i == _selection ? Accent : Paper);
		}
		_footer.Text = (_screen == "Menu" ? Brief + "\n" : "") +
			"ARROWS SELECT    ENTER CONFIRM    M AUDIO " + (_muted ? "OFF" : "ON");
	}

	private void Activate()
	{
		if (_screen == "Menu") Start(_selection);
		else if (_screen == "Pause" && _selection == 0) Resume();
		else
		{
			bool restart = (_screen == "Pause" && _selection == 1) || (_screen == "Result" && _selection == 0);
			Reload(restart);
		}
	}

	private void Reload(bool restart)
	{
		_restartMode = restart ? Mode : null;
		World.Load(ScenePath);
	}

	private void Resume()
	{
		_overlay.SetEnabled(false);
		World.SetPaused(false);
		SetScreen("Play");
	}

	protected void Finish(string title)
	{
		_result = title;
		SetScreen("Result");
		World.SetPaused(true);
		_overlay.SetEnabled(true);
		RefreshMenu();
		Sound("Clear");
	}

	public sealed override void OnUpdate(float deltaTime)
	{
		if (_mute.WasPressed)
		{
			_muted = !_muted;
			_sessionMuted = _muted;
			if (_muted) _music.Stop(); else _music.Play();
			if (!Playing) RefreshMenu();
		}
		switch (_screen)
		{
			case "Play":
				if (_pause.WasPressed || _back.WasPressed)
				{
					SetScreen("Pause");
					World.SetPaused(true);
					_overlay.SetEnabled(true);
					RefreshMenu();
				}
				else Tick(Math.Min(deltaTime, 0.05f));
				break;
			default:
				int movement = (_next.WasPressed ? 1 : 0) - (_previous.WasPressed ? 1 : 0);
				if (movement != 0) { _selection += movement; Sound("Tap", 0.4f); RefreshMenu(); }
				if (_confirm.WasPressed) Activate();
				else if (_back.WasPressed || (_screen == "Pause" && _pause.WasPressed))
				{
					if (_screen == "Pause") Resume();
					else if (_screen == "Result") Reload(false);
					else if (!Application.IsEditor) Application.RequestQuit();
				}
				break;
		}
		Observe(deltaTime);
	}

	private void Observe(float deltaTime)
	{
		if (_report is null) return;
		// Count the same stress condition whose frame interval is reported, even after entities are removed.
		if (_loaded && Playing)
		{
			int count = World.EntityCount;
			if (count > _peakEntities) { _peakEntities = count; _frameAtPeak = 0; }
			if (count == _peakEntities) _frameAtPeak = Math.Max(_frameAtPeak, deltaTime * 1000);
			_peakFrame = Math.Max(_peakFrame, deltaTime * 1000);
		}
		_sampleTime += deltaTime;
		if (_sampleTime < 0.035f) return;
		_sampleTime = 0;
		try
		{
			File.WriteAllText(_report, JsonSerializer.Serialize(new
			{
				Screen = _screen, Selection = _selection, Mode, Result = _result, Entities = World.EntityCount,
				PeakEntities = _peakEntities, FrameAtPeakMs = _frameAtPeak, PeakFrameMs = _peakFrame,
				Audio = _music.IsPlaying, OneShots = _oneShots, Game = _loaded ? Snapshot() : null
			}));
		}
		catch (IOException) { }
	}

	protected abstract void Build();
	protected abstract void Tick(float dt);
	protected abstract object Snapshot();

	protected SpriteRenderer Sprite(string name, string path, Vector2 position, Vector2 size, int order = 0, Vector3? tint = null)
	{
		var entity = World.CreateEntity(name);
		entity.Transform.Position = position;
		return entity.AddComponent<SpriteRenderer>(renderer =>
		{
			renderer.Texture = TextureAsset.FromPath(path);
			renderer.SetRegion(Vector2.Zero, Vector2.One, size);
			renderer.Order = order;
			if (tint is Vector3 color) renderer.SetColor(color);
		});
	}

	protected SpriteRenderer Rect(string name, float x, float y, float width, float height, Vector3 tint, int order = 0)
		=> Sprite(name, "Art/Pixel.png", new(x, y), new(width, height), order, tint);

	protected TextRenderer Label(string name, string value, float x, float y, float size, Vector3 tint)
	{
		var entity = World.CreateEntity(name);
		entity.Transform.Position = new(x, y);
		return entity.AddComponent<TextRenderer>(label =>
		{
			label.SetAssetField("Font", "Fonts/Arcade.lnfont");
			label.SetField("Size", size);
			label.SetField("Color", tint);
			label.SetField("Order", 120);
			label.Text = value;
		});
	}

	protected static RigidBody2D Box(Entity entity, Vector2 size, BodyType kind, float bounce = 0, int layer = 0, uint mask = Scene.AllLayers)
	{
		var body = entity.AddComponent<RigidBody2D>(value => value.Configure(kind, fixedRotation: true));
		entity.AddComponent<BoxCollider2D>(box =>
		{
			box.Configure(size, friction: 0, restitution: bounce);
			box.Layer = layer;
			box.CollidesWith = mask;
		});
		return body;
	}

	protected static RigidBody2D Ball(Entity entity, float radius, float bounce = 1, int layer = 0, uint mask = Scene.AllLayers)
	{
		var body = entity.AddComponent<RigidBody2D>(value => value.Configure(BodyType.Dynamic, fixedRotation: true));
		entity.AddComponent<CircleCollider2D>(circle =>
		{
			circle.Configure(radius, friction: 0, restitution: bounce);
			circle.Layer = layer;
			circle.CollidesWith = mask;
		});
		return body;
	}

	protected static float MoveTowards(float value, float target, float step)
		=> value + Math.Clamp(target - value, -step, step);
}

public sealed class Impact : Behaviour
{
	internal Action<Entity>? Began { get; set; }
	internal Action<Entity>? Ended { get; set; }
	public override void OnCollision(Entity other) => Began?.Invoke(other);
	public override void OnCollisionEnd(Entity other) => Ended?.Invoke(other);
}
