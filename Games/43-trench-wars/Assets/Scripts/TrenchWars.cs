using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class TrenchWars : TierFiveGame
{
	private const int Width = 252, Height = 112, Crew = 8;
	private const float Scale = 4.44f;
	private static readonly Vector2 Origin = new(-559,-244);
	private static readonly string[] Arsenal = ["SEED POD","BLOOM SHELL","BURROW ORB"];
	private sealed class Thrower(SpriteRenderer art, int team)
	{
		public readonly SpriteRenderer Art = art;
		public readonly int Team = team;
		public Vector2 At, Speed;
		public int Health = 100;
	}
	private readonly Thrower[] _crew = new Thrower[Crew];
	private readonly PixelMask _ground = new(Width,Height);
	private readonly List<SpriteRenderer>[] _rows = new List<SpriteRenderer>[Height];
	private readonly bool[] _dirty = new bool[Height];
	private readonly Entity[] _trail = new Entity[14];
	private readonly float[] _trailTime = new float[14];
	private readonly Vector2[] _trace = new Vector2[14];
	private SpriteRenderer _shell = null!, _aim = null!, _blast = null!, _charge = null!;
	private TextRenderer _note = null!;
	private Vector2 _shot, _speed, _blastAt;
	private float _angle, _power, _wind, _clock, _flight, _settle, _flash, _notice, _ai;
	private int _turn, _side, _armer, _weapon, _round, _spin, _shots, _detonations, _carved, _dealt, _turns;
	private bool _air, _held;
	private readonly Random _random = new(43181);

	protected override string Title => "Trench Wars";
	protected override string Subtitle => "GALESHELL ARENA";
	protected override string Brief => "TAKE TURNS / READ THE WIND / CARVE THE RIDGE";
	protected override string Controls => "A D WALK   W S AIM   1-3 POD   SPACE HOLD / RELEASE   ENTER PASS";
	protected override string[] Modes => ["RIDGE VS CPU","LOCAL TEAMS","HIGH WIND"];
	protected override Vector3 Accent => new(1,0.72f,0.46f);
	protected override Vector3 Secondary => new(0.60f,0.84f,1);

	protected override void Build()
	{
		for (int y = 0; y < Height; y++) _rows[y] = [];
		for (int i = 0; i < Crew; i++)
			_crew[i] = new(Piece("Galeshell cadet",1,Vector2.Zero,new(37,42), i < 4 ? Accent : Secondary,21),i / 4);
		_shell = Piece("Seed meteor",0,Vector2.Zero,new(17),Paper,23);
		_blast = Piece("Cloudburst",0,Vector2.Zero,new(42),Accent,24);
		_aim = Rect("Launch aim",0,0,64,4,Secondary,18);
		Rect("Charge rail", -364,-270,226,9,Accent * 0.26f,10);
		_charge = Rect("Charge fill",-477,-270,2,7,Accent,11);
		_note = Label("Round notice","",0,256,16,Paper);
		for (int i = 0; i < _trail.Length; i++)
		{
			_trail[i] = Piece("Wind trace",0,Vector2.Zero,new(7),Dim,15).Entity;
			_trail[i].SetVisible(false);
		}
		NextRound();
	}

	private void NextRound()
	{
		_round++;
		_ground.Clear();
		for (int x = 0; x < Width; x++)
		{
			int top = 27 + (int)(MathF.Sin(x*0.043f)*8 + MathF.Sin(x*0.108f+_round)*5);
			_ground.Fill(x,0,1,top,true);
		}
		_ground.Disk(97,31,14,true);
		_ground.Disk(168,23,13,false);
		Array.Fill(_dirty,true);
		for (int i = 0; i < _crew.Length; i++)
		{
			int x = i < 4 ? 22 + i * 15 : 229 - (i - 4) * 16;
			var player = _crew[i]; player.At = new(ToWorld(x,0).X,Ceiling(x)+16);
			player.Health = 100; player.Speed = Vector2.Zero; player.Art.Entity.SetVisible(true);
		}
		_side = 1; _settle = 0; _air = false; _turn = -1;
		Rotate();
	}

	private void Rotate()
	{
		_side = 1 - _side; _turn++; _turns++; _air = false; _settle = 0; _held = false; _power = 0; _flight = 0;
		_angle = 0.53f;
		_weapon = 0;
		_clock = 24; _ai = 0.76f;
		_wind = (_random.NextSingle() * 2 - 1) * (Mode == 2 ? 114 : 63);
		int start = _side * 4;
		for (int i = 0; i < 4; i++)
		{
			int pick = start + (_turn / 2 + i) % 4;
			if (_crew[pick].Health <= 0) continue;
			_armer = pick;
			Notice(_side == 0 ? "AMBER CREW TURN" : "TIDE CREW TURN");
			return;
		}
	}
	private static Vector2 ToWorld(float x,float y) => Origin + new Vector2(x,y) * Scale;
	private static int ToPixelX(float x) => (int)MathF.Floor((x-Origin.X)/Scale);
	private static int ToPixelY(float y) => (int)MathF.Floor((y-Origin.Y)/Scale);
	private bool Solid(Vector2 point) => _ground.IsSolid(ToPixelX(point.X),ToPixelY(point.Y));
	private float Ceiling(int x)
	{
		for (int y = Height-1; y >= 0; y--)
			if (_ground.IsSolid(x,y)) return ToWorld(x,y+1).Y;
		return Origin.Y - 65;
	}

	protected override void Simulate()
	{
		_notice -= Step; _flash -= Step;
		var player = _crew[_armer];
		if (_air) MoveShot();
		else if (_settle > 0)
		{
			if ((_settle -= Step) <= 0) EndTurn();
		}
		else if ((_clock -= Step) <= 0 || player.Health <= 0) EndTurn();
		else if (_side == 1 && Mode != 1)
		{
			if ((_ai -= Step) <= 0)
			{
				_angle = 0.38f + _random.NextSingle() * 0.34f;
				_weapon = _random.Next(0,Arsenal.Length); _power = 0.61f + _random.NextSingle() * 0.25f;
				FirePod(player);
			}
		}
		else
		{
			Vector2 drive = Drive();
			_angle = Math.Clamp(_angle + drive.Y * Step * 0.93f,0.07f,1.27f);
			if (drive.X != 0) { Walk(player, drive.X * 92 * Step); }
			for (int i = 0; i < Arsenal.Length; i++) if (Edge(49+i)) _weapon = i;
			if (Fire) { _held = true; _power = Math.Min(1,_power + Step * 1.26f); }
			else if (_held) FirePod(player);
			else if (Edge(257)) EndTurn();
		}
		foreach (var member in _crew)
		{
			if (member.Health <= 0) continue;
			member.Speed.Y -= 377 * Step;
			Vector2 next = member.At + member.Speed * Step;
			if (Solid(next - new Vector2(0,16)) && member.Speed.Y < 0) { next.Y = member.At.Y; member.Speed.Y = 0; }
			member.At = next; member.Speed.X *= 0.96f;
			if (next.Y < -303 || MathF.Abs(next.X) > 570) { member.Health = 0; member.Art.Entity.SetVisible(false); }
			member.Art.Entity.Transform.Position = member.At;
			member.Art.SetColor((member.Team == 0 ? Accent : Secondary) * (0.64f + member.Health / 278f));
		}
		for (int y = 0; y < Height; y++) if (_dirty[y]) DrawRow(y);
		for (int i = 0; i < _trail.Length; i++)
		{
			if (_trailTime[i] <= 0) continue;
			_trailTime[i] -= Step; _trail[i].SetVisible(_trailTime[i] > 0);
		}
		_shell.Entity.SetVisible(_air); _shell.Entity.Transform.Position = _shot;
		_blast.Entity.SetVisible(_flash > 0);
		if (_flash > 0)
		{
			float diameter = 32 + (1 - _flash/0.38f) * (79 + _weapon*16);
			_blast.SetRegion(Vector2.Zero,Vector2.One,new(diameter)); _blast.Entity.Transform.Position = _blastAt;
		}
		_aim.Entity.SetVisible(!_air && _settle <= 0);
		var heading = Heading();
		_aim.Entity.Transform.State = new() { Position = player.At + heading*46, Rotation = MathF.Atan2(heading.Y,heading.X)*180/MathF.PI, Scale=Vector2.One };
		float width = Math.Max(2,_power*225);
		_charge.SetRegion(Vector2.Zero,Vector2.One,new(width,7)); _charge.Entity.Transform.Position = new(-477+width/2,-270);
		if (_notice <= 0) _note.Text = "";
		Status(0,$"ROUND {_round}/2   TURN {_turn+1:00}");
		Status(1,$"AMBER {_crew.Count(p => p.Team == 0 && p.Health>0)}   TIDE {_crew.Count(p => p.Team == 1 && p.Health>0)}");
		Status(2,$"WIND {_wind:+00;-00;00}   {Arsenal[_weapon]}");
	}
	private void Walk(Thrower member, float delta)
	{
		var guess = member.At + new Vector2(delta,0);
		if (MathF.Abs(guess.X)>540 || Solid(guess + new Vector2(0,-2))) return;
		if (Solid(guess-new Vector2(0,16))) guess.Y += 6;
		member.At = guess; member.Art.FlipX = delta < 0;
	}
	private Vector2 Heading() => new((_side == 0 ? 1 : -1)*MathF.Cos(_angle),MathF.Sin(_angle));
	private void FirePod(Thrower member)
	{
		_held = false; _air = true; _flight = 0; _shots++;
		var heading = Heading(); _shot = member.At + heading*26;
		_speed = heading * (213 + 552 * _power);
		Sound("Tap",0.40f);
	}
	private void MoveShot()
	{
		Vector2 old = _shot;
		_flight += Step;
		_speed += new Vector2(_wind,-411) * Step; _shot += _speed*Step;
		if ((int)(_flight*60) % 5 == 1)
		{
			int i = _spin++ % _trail.Length;
			_trace[i] = _shot; _trailTime[i] = 0.47f;
			_trail[i].Transform.Position = _trace[i]; _trail[i].SetVisible(true);
		}
		if (_shot.Y < -308 || MathF.Abs(_shot.X)>610 || _flight > 5.0f) { Explode(_shot); return; }
		for (int i = 1; i <= 4; i++)
		{
			Vector2 point = Vector2.Lerp(old,_shot,i/4f);
			if (Solid(point) || _flight > 0.20f && _crew.Any(member => member.Health > 0 && Near(member.At,point,18)))
			{
				Explode(point); return;
			}
		}
	}
	private void Explode(Vector2 at)
	{
		_air = false; _settle = 0.81f; _detonations++; _flash = 0.38f; _blastAt = at; _power = 0;
		int radius = _weapon switch { 1 => 16, 2 => 11, _ => 13 };
		int y = ToPixelY(at.Y) - (_weapon == 2 ? 5 : 1);
		_carved += _ground.Disk(ToPixelX(at.X),y,radius,false);
		for (int row = Math.Max(0,y-radius); row <= Math.Min(Height-1,y+radius); row++) _dirty[row]=true;
		foreach (var member in _crew)
		{
			float gap = Vector2.Distance(member.At, at);
			float range = radius * Scale * 1.1f;
			if (member.Health <= 0 || gap >= range) continue;
			int impact = (int)((1-gap/range)*55) + 11;
			member.Health -= impact; _dealt += impact;
			member.Speed += new Vector2(Math.Sign(member.At.X-at.X)*impact*3.2f,impact*4.3f);
			member.Art.Entity.SetVisible(member.Health>0);
		}
		Sound("Break",0.67f);
	}
	private void EndTurn()
	{
		bool amber = _crew.Any(member => member.Team == 0 && member.Health > 0);
		bool tide = _crew.Any(member => member.Team == 1 && member.Health > 0);
		if (amber && tide) { Rotate(); return; }
		if (_round == 2 || !amber) Finish(amber ? "AMBER HOLDS THE RIDGE" : "TIDE HOLDS THE RIDGE");
		else { Sound("Clear"); NextRound(); }
	}
	private void DrawRow(int y)
	{
		_dirty[y] = false;
		var row = _ground.Row(y);
		var pool = _rows[y];
		Vector3 shade = new Vector3(0.76f,0.53f,0.49f) * (0.62f + y % 4 * 0.12f);
		int count = 0;
		for (int x = 0; x < Width;)
		{
			if (!row[x]) { x++; continue; }
			int left=x;
			while (x < Width && row[x]) x++;
			var point = ToWorld((left+x)/2f,y+0.5f);
			if (count==pool.Count) pool.Add(Rect("Soil row span",point.X,point.Y,1,Scale,shade,4));
			var sprite = pool[count++];
			sprite.SetRegion(Vector2.Zero,Vector2.One,new((x-left)*Scale+0.012f,Scale+0.012f));
			Paint(sprite,point,shade);
		}
		for (int i=count; i<pool.Count; i++) pool[i].Entity.SetVisible(false);
	}
	private void Notice(string text) { _notice = 1.55f; _note.Text = text; }
	protected override object Snapshot() => new { Round = _round, Turns = _turns, Shots = _shots, Bursts = _detonations, Pixels = _carved, Damage = _dealt, Air = _air, Wind = _wind };
}
