using Lion.Engine;
using System.Numerics;

namespace LionArcade;

public sealed class GirderClimb : TierTwoGame
{
	private static readonly OneWaySurface[] Decks =
	[
		new(new(-542,-234),new(542,-228)),new(new(-467,-122),new(518,-150)),
		new(new(-518,-36),new(450,-4)),new(new(-447,102),new(519,72)),
		new(new(-514,191),new(490,214))
	];
	private static readonly (float X,int Low)[] Ladders = [(-278,0),(298,0),(-354,1),(231,1),(-211,2),(349,2),(-308,3),(246,3)];
	private readonly List<Roller> _rollers = new(16);
	private Entity _worker, _hammer, _flag;
	private Vector2 _feet;
	private float _vertical, _power, _safe, _rollClock;
	private int _deck, _climb = -1, _shift, _lives, _climbs, _jumps, _cleared, _smashed;
	private sealed class Roller(Entity entity, int level, float direction)
	{
		internal readonly Entity Art = entity;
		internal int Deck = level;
		internal float Direction = direction, Fall;
	}
	protected override string Title => "Girder Climb";
	protected override string Subtitle => "SKYHOOK FOUNDRY";
	protected override string Brief => "REACH THE BEACON ABOVE THE ROLLING DRUMS";
	protected override string Controls => "A / D MOVE   W / S LADDER   SPACE JUMP";
	protected override string[] Modes => ["DAY SHIFT / 5 LIVES", "HOT SHIFT / 3 LIVES"];
	protected override Vector3 Accent => new(1,0.72f,0.41f);
	protected override Vector3 Secondary => new(0.53f,0.81f,0.92f);
	protected override void Build()
	{
		for(int i = 0; i < Decks.Length; i++)
		{
			var span = Decks[i];
			Vector2 mid = (span.Left + span.Right)*0.5f;
			var girder = Rect("Sloped girder",mid.X,mid.Y-8,Vector2.Distance(span.Left,span.Right),13,Secondary*(0.44f+i*0.09f),6);
			girder.Entity.Transform.Rotation = MathF.Atan2(span.Right.Y-span.Left.Y,span.Right.X-span.Left.X)*180/MathF.PI;
			for(int j = 1; j < 14; j++)
			{
				Vector2 p = Vector2.Lerp(span.Left,span.Right,j/14f);
				Rect("Riveted bracing",p.X,p.Y-15,17,5,Secondary*0.35f,5).Entity.Transform.Rotation = j%2==0 ? 30 : -30;
			}
		}
		foreach(var ladder in Ladders)
		{
			Decks[ladder.Low].TryHeight(ladder.X,out float baseY);
			Decks[ladder.Low+1].TryHeight(ladder.X,out float top);
			float height = top-baseY;
			Rect("Ladder left rail",ladder.X-11,(baseY+top)/2,3,height,Accent*0.66f,4);
			Rect("Ladder right rail",ladder.X+11,(baseY+top)/2,3,height,Accent*0.66f,4);
			for(float y=baseY+8;y<top;y+=14) Rect("Ladder rung",ladder.X,y,22,3,Accent*0.52f,4);
		}
		_worker = Piece("Skyhook mechanic",1,Vector2.Zero,new(38,42),Paper,15).Entity;
		_hammer = Piece("Magnetic press",3,new(-95,-197),new(34),Accent,11).Entity;
		_flag = Piece("Foundry beacon",3,new(391,221),new(46),Secondary,11).Entity;
		_lives = Mode == 0 ? 5 : 3;
		_shift = 1;
		ResetWorker();
		Hud();
	}
	private void ResetWorker()
	{
		_feet = new(-278,-232);
		Decks[0].TryHeight(_feet.X, out _feet.Y);
		_worker.Transform.Position = _feet + new Vector2(0,19);
		_deck = 0; _climb = -1; _vertical = 0; _safe = 1.3f; _power = 0;
	}
	protected override void Simulate()
	{
		_safe -= Step; _power -= Step;
		Vector2 input = Drive();
		bool jump = Edge(32);
		if (_climb < 0 && input.Y != 0)
		{
			int choice = Array.FindIndex(Ladders, ladder => MathF.Abs(ladder.X-_feet.X) < 19 && (input.Y > 0 ? ladder.Low == _deck : ladder.Low+1 == _deck));
			if (choice >= 0) { _climb = choice; _climbs++; _deck = -1; Sound("Tap",0.31f); }
		}
		if (_climb >= 0)
		{
			var ladder = Ladders[_climb];
			Decks[ladder.Low].TryHeight(ladder.X,out float low);
			Decks[ladder.Low+1].TryHeight(ladder.X,out float high);
			_feet.X = ladder.X; _feet.Y = Math.Clamp(_feet.Y + input.Y * 166 * Step,low,high);
			if ((_feet.Y == low && input.Y < 0) || (_feet.Y == high && input.Y > 0))
			{ _deck = _feet.Y == low ? ladder.Low : ladder.Low+1; _climb = -1; }
		}
		else
		{
			Vector2 next = _feet + new Vector2(input.X*236*Step,0);
			next.X = Math.Clamp(next.X,-541,541);
			if (jump && _deck >= 0) { _vertical = 375; _deck = -1; _jumps++; Sound("Tap"); }
			if (_deck >= 0 && Decks[_deck].TryHeight(next.X,out float top)) next.Y = top;
			else
			{
				_deck = -1; _vertical -= 1060 * Step; next.Y += _vertical * Step;
				int best = -1;
				float cut = 2;
				for(int i=0;i<Decks.Length;i++)
					if (Decks[i].TryLand(_feet,next,out _,out float at) && at<cut){ cut=at; best=i; }
				if(best>=0)
				{
					_deck=best; _vertical=0;
					if (!Decks[best].TryHeight(next.X,out next.Y)) { next.X = Math.Clamp(next.X,Decks[best].Left.X,Decks[best].Right.X); Decks[best].TryHeight(next.X,out next.Y); }
				}
			}
			_feet = next;
		}
		_worker.Transform.Position = _feet + new Vector2(0,19);
		if(_hammer.IsVisible && Vector2.DistanceSquared(_worker.Transform.Position,_hammer.Transform.Position)<28*28)
		{ _power=7; _hammer.SetVisible(false); Sound("Start"); Hud(); }
		if((_rollClock -= Step)<=0)
		{
			var art=Piece("Flywheel drum",0,new(-490,217),new(30),Accent,10);
			_rollers.Add(new(art.Entity,4,1));
			_rollClock=Math.Max(0.81f,2.55f-0.29f*_shift-Mode*0.35f);
		}
		for(int i=_rollers.Count-1;i>=0;i--)
		{
			var roller=_rollers[i]; Vector2 p=roller.Art.Transform.Position;
			p.X+=roller.Direction*(158+Mode*34+_shift*16)*Step;
			if(roller.Deck>=0 && Decks[roller.Deck].TryHeight(p.X,out float y)) { p.Y=y+15; roller.Fall=0; }
			else
			{
				roller.Fall-=730*Step; p.Y+=roller.Fall*Step;
				if(roller.Deck>0 && Decks[roller.Deck-1].TryHeight(p.X,out float low) && p.Y<=low+15)
				{ roller.Deck--; p.Y=low+15; roller.Direction*=-1; }
				else if(MathF.Abs(p.X)>540) {p.X=Math.Clamp(p.X,-540,540);roller.Direction*=-1; if(roller.Deck==0) roller.Deck=-1;}
			}
			roller.Art.Transform.Position=p; roller.Art.Transform.Rotation+=roller.Direction*210*Step;
			bool remove=p.Y < -280;
			if(Vector2.DistanceSquared(p,_worker.Transform.Position)<27*27)
			{
				if(_power>0){ remove=true; _smashed++; Sound("Break"); Hud(); } else if (_safe<=0){ Lose(); return; }
			}
			if(remove){ roller.Art.Destroy(); _rollers.RemoveAt(i); }
		}
		if (_feet.Y < -280) { Lose(); return; }
		if (_deck == 4 && MathF.Abs(_feet.X - _flag.Transform.Position.X) < 28)
		{
			_cleared++;
			if(_shift==3){ Finish("SKYHOOK ONLINE"); return; }
			_shift++; foreach(var roller in _rollers) roller.Art.Destroy(); _rollers.Clear();
			_hammer.SetVisible(true); ResetWorker(); Sound("Clear"); Hud();
		}
	}
	private void Lose()
	{
		_lives--; Sound("Miss"); Hud();
		if(_lives==0) Finish("FOUNDRY CLOSED"); else ResetWorker();
	}
	private void Hud()
	{
		Status(0,$"SHIFT {_shift} / 3  LIVES {_lives}"); Status(1,_power>0 ? "PRESS CHARGED" : "SKYHOOK WORKS"); Status(2,$"DRUMS BROKEN {_smashed}");
	}
	protected override object Snapshot() => new { Deck = _deck, Climb = _climbs, Jumps = _jumps, Cleared = _cleared, Hammer = _power > 0, Drums = _rollers.Count, X = _feet.X, Y = _feet.Y };
}
