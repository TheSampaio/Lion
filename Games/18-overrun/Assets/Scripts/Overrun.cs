using Lion.Engine;
using System.Numerics;

namespace LionArcade;

public sealed class Overrun : TierTwoGame
{
	private const int EnemyLayer=12;
	private readonly Enemy[] _enemy=new Enemy[220];
	private readonly Dictionary<Entity,Enemy> _targets=[];
	private readonly Bolt[] _bolts=new Bolt[34];
	private readonly Entity[] _civilians=new Entity[8];
	private readonly bool[] _rescued=new bool[8];
	private SpriteRenderer _guard;
	private Vector2 _position;
	private float _fire,_grace,_time;
	private int _beat,_wave,_live,_hull,_saved,_score,_shots,_hits,_queries;
	private sealed class Enemy(SpriteRenderer art,RigidBody2D body,int index)
	{
		public readonly SpriteRenderer Art=art;
		public readonly RigidBody2D Body=body;
		public readonly int Index=index;
		public Vector2 Position;
		public bool Living;
		public int Armor;
	}
	private sealed class Bolt(Entity art) { public readonly Entity Art=art; public Vector2 Position,Velocity; public float Age; }
	protected override string Title=>"Overrun";
	protected override string Subtitle=>"SIGNAL DISTRICT EXTRACTION";
	protected override string Brief=>"SURVIVE THREE SURGES / GUIDE THE CIVILIANS OUT";
	protected override string Controls=>"WASD MOVE   ARROWS FIRE / TWIN STICKS";
	protected override string[] Modes=>["EVAC / 6 HULL","SURGE / 4 HULL"];
	protected override Vector3 Accent=>new(0.72f,1,0.50f);
	protected override Vector3 Secondary=>new(0.59f,0.76f,1);
	protected override void Build()
	{
		Rect("Arena boundary",0,-256,1120,2,Accent*0.62f);
		Rect("Arena upper rail",0,256,1120,2,Accent*0.62f);
		for(int i=0;i<13;i++)
		{
			Rect("Circuit floor seam",(i-6)*85,0,1,510,Secondary*0.19f,-4);
			Rect("Circuit lane",0,(i-6)*39,1100,1,Secondary*0.15f,-4);
		}
		_guard=Piece("Evac guard",1,Vector2.Zero,new(40),Paper,16);
		for(int i=0;i<_enemy.Length;i++)
		{
			var art=Piece("Signal swarm",i%13==0?3:2,Vector2.Zero,new(i%13==0?32:22),Accent,10);
			var item=new Enemy(art,Box(art.Entity,new(20),BodyType.Kinematic,layer:EnemyLayer,mask:0),i);
			_enemy[i]=item; _targets.Add(art.Entity,item);
			art.Entity.SetEnabled(false);
		}
		for(int i=0;i<_bolts.Length;i++)
		{
			var art=Rect("Evac pulse",0,0,9,4,Secondary,15).Entity;
			art.SetVisible(false); _bolts[i]=new(art);
		}
		for(int i=0;i<_civilians.Length;i++)
			_civilians[i]=Piece("District civilian",0,Vector2.Zero,new(19),new(1,0.76f,0.39f),12).Entity;
		_hull=Mode==0?6:4;
		BeginSurge();
	}
	private void BeginSurge()
	{
		_wave++; _time=0; _live=70+_wave*45;
		_position=Vector2.Zero; _guard.Entity.Transform.Position=_position; _grace=1.4f;
		for(int i=0;i<_enemy.Length;i++)
		{
			var e=_enemy[i];e.Living=i<_live;
			e.Art.Entity.SetEnabled(e.Living);
			e.Armor=i%13==0?2:1;
			float theta=i*2.39996f;
			e.Position=new Vector2(MathF.Cos(theta)*552,MathF.Sin(theta)*247)*(0.73f+(i%5)*0.062f);
			e.Art.SetColor(e.Armor>1?Accent:Secondary*(0.59f+(i%4)*0.115f));
			e.Art.Entity.Transform.Position=e.Position;
			e.Body.SetPosition(e.Position);
		}
		Array.Clear(_rescued);
		for(int i=0;i<_civilians.Length;i++)
		{
			_civilians[i].Transform.Position=new((i%4-1.5f)*233,(i/4*2-1)*159);
			_civilians[i].SetVisible(true);
		}
		foreach(var bolt in _bolts){bolt.Age=0;bolt.Art.SetVisible(false);}
		Hud();
	}
	protected override void Simulate()
	{
		_time+=Step; _fire-=Step; _grace-=Step;
		Vector2 move=new(Axis(0,1),Axis(3,2)), aim=new(Axis(4,5),Axis(7,6));
		if(Input.IsGamepadConnected())
		{
			var left=new Vector2(Input.GetGamepadAxis(0),-Input.GetGamepadAxis(1)); var right=new Vector2(Input.GetGamepadAxis(2),-Input.GetGamepadAxis(3));
			if(left.LengthSquared()>0.06f) move=left;
			if(right.LengthSquared()>0.10f) aim=right;
		}
		_position=Vector2.Clamp(_position+Unit(move)*(350*Step),new(-534,-235),new(534,235));
		_guard.Entity.Transform.Position=_position;
		_guard.SetColor(_grace>0&&((int)(_grace*12)%2!=0)?Secondary:Paper);
		if (aim.LengthSquared()>0.01f && _fire<=0)
		{
			foreach(var b in _bolts)
			{
				if(b.Age>0) continue;
				Vector2 heading=Unit(aim);
				b.Age=0.79f;b.Position=_position+heading*20;b.Velocity=heading*880;
				b.Art.Transform.State=new(){Position=b.Position,Rotation=MathF.Atan2(heading.Y,heading.X)*180/MathF.PI,Scale=Vector2.One};
				b.Art.SetVisible(true);_shots++;_fire=0.11f;Sound("Tap",0.26f); break;
			}
		}
		if (++_beat % 2==0)
		{
			foreach(var e in _enemy)
			{
				if(!e.Living) continue;
				Vector2 vector=_position-e.Position;
				Vector2 pace=Unit(vector+new Vector2(-vector.Y,vector.X)*(e.Index%5-2)*0.075f);
				e.Position+=pace*((e.Armor==2?56:72)+e.Index%7*4+_wave*13+Mode*18)*Step*2;
				e.Body.SetPosition(e.Position);
			}
			if(_grace<=0 && World.OverlapCircle(_position,15,Span<Entity>.Empty,layers:1u<<EnemyLayer)>0)
			{
				_hull--; _grace=1.08f; Sound("Miss"); Hud();
				if(_hull==0){Finish("DISTRICT LOST");return;}
			}
		}
		foreach(var b in _bolts)
		{
			if(b.Age<=0) continue;
			b.Age-=Step;
			Vector2 travel=b.Velocity*Step; _queries++;
			if(World.CastCircle(b.Position,4,travel,out var hit,layers:1u<<EnemyLayer)&&_targets.TryGetValue(hit.Entity,out var enemy)&&enemy.Living)
			{
				b.Age=0;
				if(--enemy.Armor==0)
				{
					enemy.Living=false; enemy.Art.Entity.SetEnabled(false); _live--; _hits++; _score+=70;
					Sound("Break",0.35f); Hud();
				}
				else enemy.Art.SetColor(Accent*0.56f);
			}
			b.Position+=travel;
			if(b.Age<=0||MathF.Abs(b.Position.X)>579||MathF.Abs(b.Position.Y)>273){b.Age=0;b.Art.SetVisible(false);}
			else b.Art.Transform.Position=b.Position;
		}
		for(int i=0;i<_civilians.Length;i++)
		{
			if(_rescued[i]||Vector2.DistanceSquared(_civilians[i].Transform.Position,_position)>=31*31) continue;
			_rescued[i]=true; _civilians[i].SetVisible(false); _saved++; _score+=500;
			Sound("Clear",0.48f);Hud();
		}
		if(_live==0){if(_wave==3)Finish("DISTRICT EVACUATED");else BeginSurge();}
	}
	private void Hud()
	{
		Status(0,$"SURGE {_wave} / 3  HULL {_hull}");Status(1,$"RESCUED {_saved:00}  SCORE {_score:00000}");Status(2,$"SWARM {_live:000}");
	}
	protected override object Snapshot()=>new{Wave=_wave,Enemies=_live,Saved=_saved,Shots=_shots,Hits=_hits,Queries=_queries,X=_position.X,Y=_position.Y};
}
