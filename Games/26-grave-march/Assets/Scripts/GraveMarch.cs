using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class GraveMarch : TierThreeGame
{
	private const float FarGate = 2720;
	private readonly Entity[] _terrain = new Entity[16];
	private readonly Foe[] _foes = new Foe[13];
	private readonly Bolt[] _bolts = new Bolt[26];
	private readonly Entity[] _relics = new Entity[3];
	private readonly Vector2[] _relicPoints = new Vector2[3];
	private readonly bool[] _claimed = new bool[3];
	private Ledge[] _floor = [];
	private SpriteRenderer _lantern = null!;
	private Entity _camera, _waystone, _gate;
	private Vector2 _foot, _speed, _checkpoint;
	private float _facing = 1, _grace, _castDelay, _bossDelay, _time;
	private int _march, _lives, _plates, _weapon, _shots, _jumps, _reached, _losses, _defeated, _pickups;
	private bool _landed;
	private sealed class Foe(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Point;
		public float Home, Direction;
		public int Health;
	}
	private sealed class Bolt(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Position, Speed;
		public float Age;
		public bool Good;
	}
	protected override string Title => "Grave March";
	protected override string Subtitle => "VIGIL OF THE LAST LANTERN";
	protected override string Brief => "KEEP YOUR ARMOR / LIGHT THE WAYSTONE / DEFEAT THE WARDEN";
	protected override string Controls => "A / D MOVE   SPACE COMMIT JUMP   X THROW";
	protected override string[] Modes => ["VIGIL / 6 LIVES", "CURFEW / 3 LIVES"];
	protected override Vector3 Accent => new(1, 0.82f, 0.55f);
	protected override Vector3 Secondary => new(0.61f, 0.86f, 0.80f);

	protected override void Build()
	{
		_camera = AttachInterfaceToCamera();
		for (int i = 0; i < _terrain.Length; i++)
			_terrain[i] = Piece("Cemetery masonry", 2, Vector2.Zero, new(10), Secondary * 0.43f, 3).Entity;
		for (int i = 0; i < 24; i++)
		{
			float x = -500 + i * 145;
			Rect("Fence post", x, -164, 4, 130 + i % 4 * 11, Secondary * 0.26f, 1);
			if (i % 3 == 0) Piece("Silent headstone", 2, new(x + 31, -168), new(27, 82), Secondary * 0.34f, 2);
		}
		_lantern = Piece("Vigil courier", 1, Vector2.Zero, new(46, 51), Paper, 20);
		_waystone = Piece("Waystone", 0, new(1130, -147), new(29, 52), Secondary, 12).Entity;
		_gate = Piece("End of the vigil", 2, new(FarGate, -128), new(86, 106), Accent, 3).Entity;
		for (int i = 0; i < _relics.Length; i++)
			_relics[i] = Piece("Relic weapon", 0, Vector2.Zero, new(24, 30), Accent, 11).Entity;
		for (int i = 0; i < _foes.Length; i++)
			_foes[i] = new(Piece(i == _foes.Length - 1 ? "Cemetery warden" : "Hollow knight", 3, Vector2.Zero, i == _foes.Length - 1 ? new(112, 128) : new(46, 51), Accent, 13));
		for (int i = 0; i < _bolts.Length; i++)
		{
			var art = Rect("Vigil weapon trail", 0, 0, 23, 6, Paper, 18);
			art.Entity.SetVisible(false); _bolts[i] = new(art);
		}
		_lives = Mode == 0 ? 6 : 3;
		NewMarch();
	}
	private void NewMarch()
	{
		_march++; _time = 0; _weapon = 0;
		_floor =
		[
			new(-620, 516, -209), new(632, 1220, -209), new(1350, 2070, -209), new(2185, 3030, -209),
			new(193, 386, -90), new(394, 644, -14 + 11 * _march), new(850, 1040, -97), new(1165, 1344, -59),
			new(1532, 1765, -95), new(1948, 2154, -42), new(2310, 2480, -74)
		];
		for (int i = 0; i < _terrain.Length; i++)
		{
			_terrain[i].SetVisible(i < _floor.Length);
			if (i >= _floor.Length) continue;
			var ground = _floor[i];
			var sprite = _terrain[i].GetComponent<SpriteRenderer>()!;
			sprite.SetRegion(Vector2.Zero, Vector2.One, new(ground.Right - ground.Left, i < 4 ? 71 : 27));
			_terrain[i].Transform.Position = new((ground.Left + ground.Right) / 2, ground.Top - (i < 4 ? 35 : 13));
		}
		for (int i = 0; i < _foes.Length; i++)
		{
			var foe = _foes[i];
			float x = i == 0 ? -50 : i == _foes.Length - 1 ? 2585 : 30 + i * 195 + _march * 9;
			var footing = _floor.FirstOrDefault(ledge => x >= ledge.Left + 16 && x <= ledge.Right - 16);
			if (footing == default) { x += 123; footing = _floor.FirstOrDefault(ledge => x >= ledge.Left && x <= ledge.Right); }
			foe.Point = new(x, (footing == default ? -209 : footing.Top) + (i == _foes.Length - 1 ? 58 : 22));
			foe.Home = x; foe.Direction = -1; foe.Health = i == _foes.Length - 1 ? 13 + 5 * _march : 1 + _march / 2;
			foe.Art.Entity.Transform.Position = foe.Point; foe.Art.Entity.SetVisible(true);
		}
		_relicPoints[0] = new(-229, -184); _relicPoints[1] = new(1020, -70); _relicPoints[2] = new(1670, -65);
		for (int i = 0; i < _relics.Length; i++)
		{
			_relics[i].Transform.Position = _relicPoints[i]; _relics[i].SetVisible(true);
		}
		Array.Clear(_claimed);
		_checkpoint = new(-404, -209);
		_waystone.SetVisible(true);
		_gate.SetVisible(false);
		ResetCourier();
	}
	private void ResetCourier()
	{
		_foot = _checkpoint; _plates = 1; _grace = 1.2f; _speed = Vector2.Zero; _landed = true;
	}
	protected override void Simulate()
	{
		_time += Step; _grace -= Step; _castDelay -= Step; _bossDelay -= Step;
		float move = Drive().X;
		if (_landed)
		{
			_speed.X = move * 270;
			if (move != 0) _facing = Math.Sign(move);
		}
		if (Edge(32) && _landed)
		{
			_speed.X = (move == 0 ? 0 : _facing) * 285;
			_speed.Y = 529;
			_landed = false; _jumps++; Sound("Tap", 0.28f);
		}
		Vector2 old = _foot;
		_speed.Y -= 1150 * Step;
		_foot += _speed * Step; _foot.X = Math.Clamp(_foot.X, -550, 2890); _landed = false;
		foreach (var floor in _floor)
		{
			if (!floor.Land(old, _foot, out var land)) continue;
			_foot.Y = land.Y; _speed.Y = 0; _landed = true;
		}
		if (_foot.Y < -350) { _plates = 0; _grace = 0; Hurt(); }
		Vector2 chest = _foot + new Vector2(0, 24);
		_lantern.Entity.Transform.Position = chest;
		_lantern.FlipX = _facing < 0;
		_lantern.SetColor(_plates > 0 ? Paper : Accent);
		_camera.Transform.Position = new(Math.Clamp(_foot.X + 224, 0, FarGate - 480), 0);
		if (Key(88) && _castDelay <= 0)
		{
			_castDelay = _weapon == 1 ? 0.33f : 0.27f; _shots++;
			Throw(chest + new Vector2(_facing * 28, 2), new(_facing * (_weapon == 1 ? 614 : 735), _weapon == 1 ? 77 : 0), true);
			Sound("Tap", 0.25f);
		}
		for (int i = 0; i < _relics.Length; i++)
		{
			if (_claimed[i] || !Near(chest, _relicPoints[i], 35)) continue;
			_claimed[i] = true; _weapon = 1 + i % 2; _pickups++;
			_relics[i].SetVisible(false); Sound("Start");
		}
		if (_checkpoint.X < 0 && Near(chest, new(1130, -175), 62))
		{
			_checkpoint = new(1130, -209); _reached++; _waystone.SetVisible(false); _plates = 1; Sound("Clear");
		}
		for (int i = 0; i < _foes.Length; i++)
		{
			var foe = _foes[i]; if (foe.Health <= 0) continue;
			bool boss = i == _foes.Length - 1;
			foe.Point.X += foe.Direction * (boss ? 78 : 43 + _march * 13) * Step;
			if (MathF.Abs(foe.Point.X - foe.Home) > (boss ? 90 : 46)) foe.Direction *= -1;
			foe.Art.Entity.Transform.Position = foe.Point;
			if (Near(chest, foe.Point, boss ? 73 : 37)) Hurt();
			if (boss && chest.X > 2070 && _bossDelay <= 0)
			{
				_bossDelay = Mode == 0 ? 1.05f : 0.73f;
				for (int j = -1; j < 2; j++) Throw(foe.Point, new(-365, j * 106), false);
			}
		}
		foreach (var bolt in _bolts) AdvanceBolt(bolt, chest);
		bool open = _foes[^1].Health <= 0;
		_gate.SetVisible(open);
		if (open && _foot.X > FarGate - 30)
		{
			if (_march == 3) Finish("VIGIL COMPLETE");
			else { Sound("Clear"); NewMarch(); }
		}
		Status(0, $"VIGIL {_march} / 3   LIVES {_lives}");
		Status(1, _weapon switch { 1 => "ARC RELIC", 2 => "PIKE RELIC", _ => "IRON NEEDLE" });
		Status(2, open ? "GATE OPEN" : _plates > 0 ? "ARMOR INTACT" : "ARMOR BROKEN");
	}
	private void Throw(Vector2 point, Vector2 speed, bool good)
	{
		foreach (var bolt in _bolts)
		{
			if (bolt.Age > 0) continue;
			bolt.Position = point; bolt.Speed = speed; bolt.Age = 1.15f; bolt.Good = good;
			bolt.Art.SetColor(good ? Secondary : Accent); bolt.Art.Entity.SetVisible(true); return;
		}
	}
	private void AdvanceBolt(Bolt bolt, Vector2 chest)
	{
		if (bolt.Age <= 0) return;
		bolt.Age -= Step; bolt.Position += bolt.Speed * Step;
		if (bolt.Good)
		{
			foreach (var foe in _foes)
			{
				if (foe.Health <= 0 || !Near(bolt.Position, foe.Point, foe == _foes[^1] ? 70 : 34)) continue;
				foe.Health--; bolt.Age = 0; Sound("Hit", 0.36f);
				if (foe.Health == 0) { _defeated++; foe.Art.Entity.SetVisible(false); Sound("Break"); }
				break;
			}
		}
		else if (Near(chest, bolt.Position, 26)) { Hurt(); bolt.Age = 0; }
		bolt.Art.Entity.SetVisible(bolt.Age > 0); bolt.Art.Entity.Transform.Position = bolt.Position;
	}
	private void Hurt()
	{
		if (_grace > 0) return;
		_grace = 1.25f;
		if (_plates > 0) { _plates = 0; Sound("Break"); return; }
		_lives--; _losses++; Sound("Miss");
		if (_lives == 0) Finish("LANTERN LOST");
		else ResetCourier();
	}
	protected override object Snapshot() => new { Stage = _march, X = _foot.X, Jumps = _jumps, Throws = _shots, Pickups = _pickups, Foes = _defeated, Saves = _reached, Losses = _losses };
}
