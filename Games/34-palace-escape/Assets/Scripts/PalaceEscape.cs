using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class PalaceEscape : TierFourGame
{
	private const int LedgeLayer = 21;
	private enum Pose { Idle, Run, Leap, Hang, Climb, Duel, Guard, Stagger }
	private sealed class Warden(SpriteRenderer art, Vector2 home)
	{
		public readonly SpriteRenderer Art = art;
		public readonly Vector2 Home = home;
		public Vector2 Place = home;
		public int Health;
		public float Windup;
	}
	private readonly Ledge[] _paths =
	[
		new(-562,92,-204), new(78,450,-65), new(444,895,-199), new(899,1247,-55), new(1235,1775,-201),
		new(610,764,-107), new(1469,1585,-93)
	];
	private readonly Warden[] _wardens = new Warden[7];
	private readonly Entity[] _spikes = new Entity[9];
	private readonly Entity[] _flags = new Entity[3];
	private readonly float[] _trapAt = [-222, 168, 320, 651, 796, 1086, 1204, 1383, 1559];
	private SpriteRenderer _runner = null!;
	private SpriteAnimator _animator = null!;
	private AnimationStates<Pose> _state = null!;
	private Entity _camera, _sword, _lastGate;
	private Vector2 _foot, _motion, _hang, _start, _climbFrom;
	private float _timer, _pulse, _guard, _facing = 1;
	private int _gallery, _life, _jumps, _slashes, _hits, _hangs, _climbs, _parries, _trapBeats, _frames;
	private bool _ground, _swingHit;

	protected override string Title => "Palace Escape";
	protected override string Subtitle => "THE HOURGLASS FORTRESS";
	protected override string Brief => "CROSS THREE GALLERIES BEFORE THE SAND RUNS OUT";
	protected override string Controls => "A / D RUN   SPACE LEAP   W CLIMB   X BLADE   S PARRY";
	protected override string[] Modes => ["DUSK / 180 SECONDS", "NIGHT / 125 SECONDS"];
	protected override Vector3 Accent => new(0.98f, 0.79f, 0.55f);
	protected override Vector3 Secondary => new(0.50f, 0.86f, 0.86f);

	protected override void Build()
	{
		_camera = AttachInterfaceToCamera();
		_runner = Sprite("Fortress runner", "Art/EscapeAtlas.png", Vector2.Zero, new(65, 72), 22, Paper);
		_animator = new(_runner);
		_state = new(Pose.Idle, new Dictionary<Pose, AnimationStates<Pose>.State>
		{
			[Pose.Idle] = new(Clip(0, 1, 1)), [Pose.Run] = new(Clip(1, 4, 0.091f)), [Pose.Leap] = new(Clip(4, 2, 0.16f, false)),
			[Pose.Hang] = new(Clip(5, 1, 1)), [Pose.Climb] = new(Clip(5, 3, 0.16f, false), 0.47f),
			[Pose.Duel] = new(Clip(7, 3, 0.105f, false), 0.37f), [Pose.Guard] = new(Clip(10, 1, 1)), [Pose.Stagger] = new(Clip(11, 1, 1), 0.28f)
		});
		_animator.Play(_state.Clip);
		foreach (var floor in _paths)
		{
			float span = floor.Right - floor.Left;
			Vector2 position = new((floor.Left + floor.Right) / 2, floor.Top - 14);
			var platform = Piece("Canal sandstone", 2, position, new(span, 28), Secondary * 0.62f, 8);
			Box(platform.Entity, new(span, 28), BodyType.Static, layer: LedgeLayer, mask: 0);
			for (float x = floor.Left + 30; x < floor.Right - 10; x += 65) Rect("Lintel glyph", x, floor.Top - 9, 22, 4, Accent * 0.51f, 9);
		}
		for (int i = 0; i < 13; i++)
		{
			float x = -489 + i * 183;
			Rect("Sandstone pilaster", x, 58, 32, 360, Secondary * 0.20f, 1);
			Rect("Sandstone capital", x, 231, 78, 13, Secondary * 0.33f, 1);
			Piece("Gallery lantern", 0, new(x + 52, 113), new(25), Accent * 0.62f, 3);
		}
		for (int i = 0; i < _wardens.Length; i++)
		{
			float x = i == 0 ? -123 : 176 + i * 194;
			var floor = _paths.Where(ledge => x > ledge.Left && x < ledge.Right).MaxBy(ledge => ledge.Top);
			var home = new Vector2(x, floor.Top + 30);
			_wardens[i] = new(Piece("Gallery duelist", 3, home, new(53, 67), Accent, 16), home);
		}
		for (int i = 0; i < _trapAt.Length; i++)
		{
			float x = _trapAt[i];
			var floor = _paths.Where(ledge => x > ledge.Left && x < ledge.Right).MaxBy(ledge => ledge.Top);
			Rect("Trap pressure plate", x, floor.Top + 2, 49, 5, Accent * 0.48f, 10);
			_spikes[i] = Rect("Trap blade", x, floor.Top + 12, 7, 23, Accent, 11).Entity;
		}
		for (int i = 0; i < _flags.Length; i++)
			_flags[i] = Piece("Gallery crest", 2, new(1675, 58 + i * 24), new(53, 18), Accent, 4).Entity;
		_sword = Rect("Active blade", 0, 0, 65, 5, Accent, 24).Entity;
		_lastGate = Piece("Fortress arch", 2, new(1696, -146), new(72, 108), Secondary, 7).Entity;
		_timer = Mode == 0 ? 180 : 125;
		_life = Mode == 0 ? 6 : 4;
		OpenGallery();
	}
	private static SpriteAnimationClip Clip(int start, int count, float step, bool loop = true) => new(12, 1, start, count, step, new(65, 72), loop);
	private void OpenGallery()
	{
		_gallery++; _pulse = 0; _start = new(-418, -204); _foot = _start; _motion = Vector2.Zero; _ground = true;
		_guard = 1.25f;
		foreach (var foe in _wardens)
		{
			foe.Place = foe.Home; foe.Health = 1 + _gallery / 2; foe.Windup = 0.84f; foe.Art.Entity.SetVisible(true);
		}
		for (int i = 0; i < _flags.Length; i++) _flags[i].SetVisible(i < _gallery);
		Sound("Start");
	}
	private void PoseTo(Pose pose, bool force = false)
	{
		if (_state.Select(pose, force)) _animator.Play(_state.Clip, true);
	}

	protected override void Simulate()
	{
		_timer -= Step; _pulse += Step; _guard -= Step;
		if (_timer <= 0) { Finish("THE HOURGLASS EMPTIED"); return; }
		_state.Advance(Step);
		float direction = Drive().X;
		if (direction != 0 && _state.Current is not (Pose.Duel or Pose.Climb or Pose.Hang)) _facing = Math.Sign(direction);
		if (Edge(88) && _ground && _state.Current is not (Pose.Duel or Pose.Stagger))
		{
			PoseTo(Pose.Duel); _swingHit = false; _slashes++; Sound("Tap", 0.32f);
		}
		if (_state.Current == Pose.Hang)
		{
			if (Key(87) || Key(265)) { _climbFrom = _foot; PoseTo(Pose.Climb, true); _climbs++; }
			else if (Key(83)) PoseTo(Pose.Leap, true);
		}
		else if (_state.Current == Pose.Climb)
		{
			float progress = Math.Clamp(_state.Elapsed / 0.47f, 0, 1);
			_foot = Vector2.Lerp(_climbFrom, _hang + new Vector2(_facing * 34, 1), progress);
			if (progress >= 1) { _ground = true; PoseTo(Pose.Idle, true); }
		}
		else
		{
			if (_ground && _state.Current != Pose.Duel) PoseTo(Key(83) ? Pose.Guard : direction != 0 ? Pose.Run : Pose.Idle);
			else if (_state.Current == Pose.Duel && _state.Elapsed > 0.37f) PoseTo(Pose.Idle);
			float max = _state.Current switch { Pose.Run => 268, Pose.Guard => 72, Pose.Duel => 40, _ => 156 };
			_motion.X = MoveTowards(_motion.X, direction * max, 1375 * Step);
			if (Edge(32) && _ground && _state.Current != Pose.Duel)
			{
				_motion.Y = 512; _ground = false; _jumps++; PoseTo(Pose.Leap, true); Sound("Tap", 0.25f);
			}
			var prev = _foot;
			_motion.Y -= 1080 * Step;
			_foot += _motion * Step;
			_foot.X = Math.Clamp(_foot.X, -534, 1743);
			_ground = false;
			foreach (var floor in _paths)
			{
				if (!floor.Land(prev, _foot, out var landing)) continue;
				_foot.Y = landing.Y; _motion.Y = 0; _ground = true;
			}
			if (!_ground && _state.Current != Pose.Duel && direction != 0 && _motion.Y < 125) TryHang();
		}
		if (_foot.Y < -344) { _guard = 0; Hurt(); _foot = _start; _motion = Vector2.Zero; }
		int frame = _animator.Frame;
		_animator.Update(Step); if (frame != _animator.Frame) _frames++;
		Vector2 body = _foot + new Vector2(0, 29);
		_runner.Entity.Transform.Position = body; _runner.FlipX = _facing < 0;
		_camera.Transform.Position = new(Math.Clamp(_foot.X + 201, 0, 1176), 0);
		bool active = _state.Current == Pose.Duel && _animator.Frame is 1 or 2 && _state.Elapsed < 0.31f;
		_sword.SetVisible(active); _sword.Transform.Position = body + new Vector2(_facing * 53, 7);
		foreach (var foe in _wardens)
		{
			if (foe.Health <= 0 || !Near(foe.Home, body, 325)) continue;
			float face = Math.Sign(_foot.X - foe.Place.X);
			foe.Art.FlipX = face < 0;
			float place = Math.Clamp(foe.Place.X + face * 44 * Step, foe.Home.X - 45, foe.Home.X + 45);
			if (!Near(foe.Place, body, 67)) foe.Place.X = place;
			foe.Art.Entity.Transform.Position = foe.Place;
			bool blade = active && !_swingHit && Math.Abs(foe.Place.Y - body.Y) < 42 && (foe.Place.X - body.X) * _facing is >= -11 and < 108;
			if (blade)
			{
				_swingHit = true; _hits++; foe.Health--; foe.Windup = 0.78f; foe.Art.Entity.SetVisible(foe.Health > 0); Sound("Hit");
			}
			if (foe.Health <= 0 || !Near(body, foe.Place, 82)) continue;
			foe.Windup -= Step;
			foe.Art.SetColor(foe.Windup < 0.25f ? Paper : Accent);
			if (foe.Windup > 0) continue;
			foe.Windup = 0.95f - _gallery * 0.10f;
			if (Key(83) && face != _facing) { _parries++; Sound("Hit", 0.39f); }
			else Hurt();
		}
		for (int i = 0; i < _spikes.Length; i++)
		{
			float timing = (_pulse + i * 0.37f) % (2.28f - _gallery * 0.12f);
			bool up = timing is > 1.46f and < 1.88f;
			if (up) _trapBeats++;
			_spikes[i].SetVisible(up);
			if (up && Near(_foot, _spikes[i].Transform.Position, 27)) Hurt();
		}
		if (_foot.X > 1644 && _start.X < 0) _start = new(1510, -201);
		if (_foot.X > 1682 && _wardens[^1].Health <= 0)
		{
			if (_gallery == 3) Finish("FORTRESS ESCAPED"); else OpenGallery();
		}
		Status(0, $"GALLERY {_gallery} / 3   LIFE {_life}");
		Status(1, $"SAND {MathF.Ceiling(_timer):000}S");
		Status(2, _state.Current == Pose.Hang ? "W CLIMB  S DROP" : _state.Current == Pose.Guard ? "PARRY STANCE" : "HOURGLASS RUN");
	}
	private void TryHang()
	{
		var hand = _foot + new Vector2(0, 77);
		if (!World.Raycast(hand, new(0, -51), out var hit, layers: 1u << LedgeLayer) || hit.Normal.Y < 0.7f) return;
		foreach (var ledge in _paths)
		{
			float edge = _facing > 0 ? ledge.Left : ledge.Right;
			if (MathF.Abs(hit.Position.Y - ledge.Top) > 2 || MathF.Abs(_foot.X - edge) > 22 || hit.Position.Y - _foot.Y < 31) continue;
			_hang = new(edge, ledge.Top); _foot = _hang - new Vector2(_facing * 10, 51); _motion = Vector2.Zero;
			_hangs++; PoseTo(Pose.Hang, true); return;
		}
	}
	private void Hurt()
	{
		if (_guard > 0) return;
		_guard = 1.05f; _life--; _motion.Y = 208; PoseTo(Pose.Stagger, true); Sound("Miss");
		if (_life == 0) Finish("RUNNER CAPTURED");
	}
	protected override object Snapshot() => new { Gallery = _gallery, X = _foot.X, Jumps = _jumps, Slashes = _slashes, Hits = _hits, Animation = _frames, Grabs = _hangs, Climbs = _climbs, Parries = _parries, Traps = _trapBeats };
}
