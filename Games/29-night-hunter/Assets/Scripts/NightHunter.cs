using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class NightHunter : TierThreeGame
{
	private readonly SpriteAnimationClip _idle = new(8, 1, 0, 1, 1, new(67, 76));
	private readonly SpriteAnimationClip _walk = new(8, 1, 1, 4, 0.10f, new(67, 76));
	private readonly SpriteAnimationClip _chain = new(8, 1, 5, 3, 0.112f, new(67, 76), false);
	private readonly HunterFoe[] _foes = new HunterFoe[9];
	private readonly Entity[] _chainArt = new Entity[8], _pickups = new Entity[3];
	private readonly Vector2[] _pickAt = [new(-215, -157), new(720, -15), new(1610, -156)];
	private readonly bool[] _taken = new bool[3];
	private readonly Ledge[] _levels = [new(-560, 482, -198), new(480, 988, -54), new(936, 1960, -198), new(1020, 1320, -22), new(1460, 1670, -83)];
	private readonly Stair[] _stairs = [new(190, -198, 489, -54), new(949, -54, 1174, -198)];
	private SpriteRenderer _hunter = null!;
	private SpriteAnimator _animator = null!;
	private Entity _camera, _crescent, _bossMarker;
	private Vector2 _feet, _momentum, _crescentPoint;
	private int _chapter, _hull, _ammo, _face = 1, _whips, _hits, _steps, _animation, _specials, _kills;
	private float _swing, _guard, _air, _crescentTime, _bossWindup;
	private bool _onSteps, _landed, _canStrike, _crescentReturning;
	private sealed record Stair(float Left, float Start, float Right, float End)
	{
		public float Height(float x) => Start + (End - Start) * ((x - Left) / (Right - Left));
	}
	private sealed class HunterFoe(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Point;
		public int Life;
		public float Home, Direction;
	}

	protected override string Title => "Night Hunter";
	protected override string Subtitle => "THE VESPER CARILLON";
	protected override string Brief => "CLIMB THE BELFRY / TIME YOUR CHAIN / SILENCE THE WARDEN";
	protected override string Controls => "A / D WALK   W / S STAIRS   SPACE JUMP   X CHAIN   C CRESCENT";
	protected override string[] Modes => ["VESPER / 7 VITALITY", "MIDNIGHT / 5 VITALITY"];
	protected override Vector3 Accent => new(1, 0.74f, 0.53f);
	protected override Vector3 Secondary => new(0.68f, 0.74f, 1);

	protected override void Build()
	{
		_camera = AttachInterfaceToCamera();
		foreach (var floor in _levels)
		{
			Rect("Bell masonry", (floor.Left + floor.Right) / 2, floor.Top - 14, floor.Right - floor.Left, 30, Secondary * 0.33f, 4);
			Rect("Bell passage cornice", (floor.Left + floor.Right) / 2, floor.Top, floor.Right - floor.Left, 4, Secondary * 0.63f, 5);
		}
		foreach (var stair in _stairs)
			for (float x = stair.Left; x <= stair.Right; x += 16)
				Rect("Bell stair tread", x, stair.Height(x) - 6, 21, 11, Accent * 0.56f, 6);
		for (int i = 0; i < 20; i++)
		{
			float x = -461 + i * 129;
			Rect("Organ column", x, 19, 20, 457, Secondary * 0.27f, 0);
			Piece("Vesper rosette", 0, new(x, 180 + i % 3 * 23), new(39), Secondary * 0.40f, 0);
		}
		_hunter = Sprite("Vesper hunter", "Art/HunterAtlas.png", Vector2.Zero, new(67, 76), 20, Paper);
		_animator = new(_hunter);
		_animator.Play(_idle);
		for (int i = 0; i < _chainArt.Length; i++)
			_chainArt[i] = Rect("Chain link", 0, 0, 17, 4, Accent, 18).Entity;
		_crescent = Piece("Crescent", 0, Vector2.Zero, new(21, 28), Secondary, 16).Entity;
		_bossMarker = Rect("Bell warden tell", 0, 0, 165, 6, Accent, 3).Entity;
		for (int i = 0; i < _foes.Length; i++)
			_foes[i] = new(Piece(i == _foes.Length - 1 ? "Carillon warden" : "Belfry shade", 3, Vector2.Zero, i == _foes.Length - 1 ? new(116, 128) : new(43, 51), Accent, 11));
		for (int i = 0; i < _pickups.Length; i++)
			_pickups[i] = Piece("Crescent cache", 0, _pickAt[i], new(28), Secondary, 10).Entity;
		_hull = Mode == 0 ? 7 : 5;
		NextChapter();
	}
	private void NextChapter()
	{
		_chapter++; _feet = new(-377, -198); _momentum = Vector2.Zero; _guard = 1.3f; _ammo += 3;
		_landed = true; _onSteps = false; _crescentTime = 0; _swing = 0; _bossWindup = 0;
		Array.Clear(_taken);
		foreach (var item in _pickups) item.SetVisible(true);
		for (int i = 0; i < _foes.Length; i++)
		{
			float x = i == 0 ? -92 : i == _foes.Length - 1 ? 1772 : 255 + i * 158;
			float y = x is >= 510 and <= 949 ? -30 : -170;
			var foe = _foes[i]; foe.Point = new(x, i == _foes.Length - 1 ? -148 : y);
			foe.Home = x; foe.Direction = -1; foe.Life = i == _foes.Length - 1 ? 11 + _chapter * 4 : 1 + _chapter / 2;
			foe.Art.Entity.Transform.Position = foe.Point; foe.Art.Entity.SetVisible(true);
		}
	}
	protected override void Simulate()
	{
		_guard -= Step; _air -= Step; _swing -= Step;
		var move = Drive();
		if (move.X != 0 && _swing <= 0) _face = Math.Sign(move.X);
		bool wantsStair = move.Y != 0;
		Stair? stair = null;
		foreach (var course in _stairs)
		{
			if (_feet.X < course.Left - 18 || _feet.X > course.Right + 18) continue;
			float height = course.Height(Math.Clamp(_feet.X, course.Left, course.Right));
			if (_onSteps || wantsStair && MathF.Abs(height - _feet.Y) < 25) { stair = course; break; }
		}
		_onSteps = stair is not null;
		if (stair is not null)
		{
			float slopeDirection = Math.Sign(stair.End - stair.Start);
			float direction = wantsStair ? Math.Sign(move.Y) * slopeDirection : move.X;
			_feet.X = Math.Clamp(_feet.X + direction * (215 * Step), stair.Left, stair.Right);
			_feet.Y = stair.Height(_feet.X); _landed = true; _momentum = Vector2.Zero;
			if (direction != 0) _steps++;
			if (_feet.X == stair.Left || _feet.X == stair.Right) _onSteps = false;
		}
		else
		{
			if (_landed && _air <= 0) _momentum.X = move.X * (_swing > 0 ? 91 : 257);
			if (Edge(32) && _landed) { _momentum.Y = 479; _landed = false; Sound("Tap", 0.25f); }
			Vector2 last = _feet;
			_momentum.Y -= 1060 * Step;
			_feet += _momentum * Step; _landed = false;
			foreach (var level in _levels)
			{
				if (!level.Land(last, _feet, out var landing)) continue;
				_feet.Y = landing.Y; _momentum.Y = 0; _landed = true;
			}
		}
		_feet.X = Math.Clamp(_feet.X, -540, 1918);
		if (_feet.Y < -330) { _feet = new(-370, -198); _momentum = Vector2.Zero; _guard = 0; Hurt(_feet); }
		if (Edge(88) && _swing <= 0)
		{
			_swing = 0.37f; _canStrike = true; _whips++; _animator.Play(_chain, true); Sound("Tap");
		}
		else if (_swing <= 0) _animator.Play(MathF.Abs(move.X) > 0 || _onSteps ? _walk : _idle);
		int previous = _animator.Frame;
		_animator.Update(Step);
		if (_animator.Frame != previous) _animation++;
		Vector2 chest = _feet + new Vector2(0, 32);
		_hunter.Entity.Transform.Position = chest; _hunter.FlipX = _face < 0;
		_hunter.SetColor(_guard > 0 ? Paper : new(0.85f, 0.90f, 1));
		_camera.Transform.Position = new(Math.Clamp(_feet.X + 233, 0, 1410), 0);
		bool chainLive = _swing > 0 && _animator.Frame is 1 or 2;
		for (int i = 0; i < _chainArt.Length; i++)
		{
			_chainArt[i].SetVisible(chainLive);
			if (chainLive) _chainArt[i].Transform.Position = chest + new Vector2(_face * (25 + i * 15), 11 + MathF.Sin(i * 0.7f + _swing * 19) * 7);
		}
		if (chainLive && _canStrike)
		{
			_canStrike = false;
			foreach (var enemy in _foes)
			{
				float dx = (enemy.Point.X - chest.X) * _face;
				if (enemy.Life > 0 && dx > -18 && dx < 159 && MathF.Abs(enemy.Point.Y - chest.Y) < 58) Hit(enemy);
			}
		}
		if (Edge(67) && _ammo > 0 && _crescentTime <= 0)
		{
			_ammo--; _specials++; _crescentTime = 0.95f; _crescentReturning = false;
			_crescentPoint = chest + new Vector2(_face * 28, 3); Sound("Start");
		}
		UpdateCrescent(chest);
		for (int i = 0; i < _pickups.Length; i++)
		{
			if (_taken[i] || !Near(chest, _pickAt[i], 48)) continue;
			_taken[i] = true; _pickups[i].SetVisible(false); _ammo += 3; Sound("Hit");
		}
		for (int i = 0; i < _foes.Length; i++)
		{
			var enemy = _foes[i]; if (enemy.Life <= 0) continue;
			bool boss = i == _foes.Length - 1;
			enemy.Point.X += enemy.Direction * (boss ? 54 : 36 + _chapter * 5) * Step;
			if (MathF.Abs(enemy.Point.X - enemy.Home) > (boss ? 55 : 40)) enemy.Direction *= -1;
			enemy.Art.Entity.Transform.Position = enemy.Point;
			if (Near(chest, enemy.Point, boss ? 60 : 35)) Hurt(enemy.Point);
		}
		var warden = _foes[^1];
		bool duel = warden.Life > 0 && chest.X > 1450;
		_bossMarker.SetVisible(duel && _bossWindup > 0.9f);
		_bossMarker.Transform.Position = warden.Point + new Vector2(-87, -45);
		if (duel && (_bossWindup += Step) > 1.7f)
		{
			_bossWindup = 0; if (Near(chest, warden.Point - new Vector2(75, 0), 120)) Hurt(warden.Point);
		}
		if (warden.Life <= 0 && _feet.X > 1858)
		{
			if (_chapter == 3) Finish("CARILLON SILENCED"); else { Sound("Clear"); NextChapter(); }
		}
		Status(0, $"BELFRY {_chapter} / 3   LIFE {_hull}");
		Status(1, $"AMMO {_ammo:00}   SHADES {_kills:00}");
		Status(2, duel ? $"WARDEN {warden.Life:00}" : _onSteps ? "STAIR CLIMB" : "VESPER WATCH");
	}
	private void UpdateCrescent(Vector2 chest)
	{
		_crescentTime -= Step;
		_crescent.SetVisible(_crescentTime > 0);
		if (_crescentTime <= 0) return;
		if (_crescentTime < 0.47f) _crescentReturning = true;
		_crescentPoint += (_crescentReturning ? Unit(chest - _crescentPoint) : new Vector2(_face, 0.12f)) * (690 * Step);
		_crescent.Transform.Position = _crescentPoint;
		_crescent.Transform.Rotation += 590 * Step;
		foreach (var enemy in _foes)
		{
			if (enemy.Life <= 0 || !Near(_crescentPoint, enemy.Point, 32)) continue;
			Hit(enemy); _crescentTime = 0; break;
		}
	}
	private void Hit(HunterFoe enemy)
	{
		enemy.Life--; _hits++; Sound("Hit", 0.50f);
		if (enemy.Life == 0) { enemy.Art.Entity.SetVisible(false); _kills++; Sound("Break", 0.46f); }
	}
	private void Hurt(Vector2 source)
	{
		if (_guard > 0) return;
		_hull--; _guard = 1.15f; _air = 0.27f;
		_momentum = new(source.X < _feet.X ? 217 : -217, 265); _landed = false; _onSteps = false;
		Sound("Miss");
		if (_hull == 0) Finish("HUNTER LOST");
	}
	protected override object Snapshot() => new { Chapter = _chapter, Steps = _steps, Swings = _whips, Hits = _hits, AnimationChanges = _animation, Specials = _specials, X = _feet.X };
}
