using Lion.Engine;
using System.Numerics;

namespace LionArcade;

public sealed class ScannerPatrol : TierTwoGame
{
	private const float Extent=1880;
	private readonly Drone[] _drones=new Drone[12];
	private readonly Colony[] _settlers=new Colony[7];
	private readonly Shot[] _shots=new Shot[18];
	private readonly Entity[] _terrain=new Entity[34];
	private Entity _ship,_camera,_radarShip;
	private Camera2D _view=null!;
	private Vector2 _position,_velocity;
	private float _firing,_grace,_time;
	private int _wave,_hull,_saved,_lost,_hits,_wraps,_abductions,_frozenDir=1;
	private sealed class Drone(Entity art,Entity dot,int index) { public readonly Entity Art=art,Dot=dot;public readonly int Index=index;public Vector2 Point;public int Target;public bool Live,Carry; }
	private sealed class Colony(Entity art,Entity dot) { public readonly Entity Art=art,Dot=dot;public Vector2 Point;public int State; }
	private sealed class Shot(Entity art) { public readonly Entity Art=art;public Vector2 Point;public float Age,Speed; }
	protected override string Title=>"Scanner Patrol";
	protected override string Subtitle=>"HORIZON BELT RESPONSE";
	protected override string Brief=>"PATROL THE LOOP / BREAK ABDUCTIONS IN FLIGHT";
	protected override string Controls=>"WASD THRUST   SPACE PULSE";
	protected override string[] Modes=>["ALERT / 5 HULL","LOCKDOWN / 3 HULL"];
	protected override Vector3 Accent=>new(0.49f,1,0.81f);
	protected override Vector3 Secondary=>new(0.79f,0.59f,1);
	protected override void Build()
	{
		_view=World.FindComponent<Camera2D>()!;
		_camera=_view.Entity;
		for(int i=0;i<World.EntityCount;i++)
		{
			Entity root=World.GetEntity(i);
			if(root!=Entity&&root!=_camera&&!root.Parent.IsValid) root.SetParent(_camera,false);
		}
		var radar=Rect("Radar glass",0,246,400,55,new(0.06f,0.13f,0.16f),30).Entity;
		radar.SetParent(_camera,false);
		Rect("Radar horizon",0,230,394,2,Accent*0.35f,31).Entity.SetParent(_camera,false);
		_radarShip=Rect("Radar patrol",0,244,8,6,Paper,36).Entity;_radarShip.SetParent(_camera,false);
		for(int i=0;i<_terrain.Length;i++)
		{
			var decor=Piece("Lunar escarpment",2,Vector2.Zero,new(142,45+i%4*12),Secondary*(0.36f+i%4*0.052f),3);
			_terrain[i]=decor.Entity;
		}
		for(int i=0;i<_settlers.Length;i++)
		{
			var art=Piece("Horizon settler",0,Vector2.Zero,new(22),Accent,12).Entity;
			var dot=Rect("Radar settler",0,0,5,4,Accent,34).Entity;dot.SetParent(_camera,false);
			_settlers[i]=new(art,dot);
		}
		for(int i=0;i<_drones.Length;i++)
		{
			var art=Piece("Belt raider",3,Vector2.Zero,new(43,35),Secondary,11).Entity;
			var dot=Rect("Radar raider",0,0,5,5,Secondary,34).Entity;dot.SetParent(_camera,false);
			_drones[i]=new(art,dot,i);
		}
		for(int i=0;i<_shots.Length;i++) _shots[i]=new(Rect("Patrol pulse",0,0,25,3,Paper,13).Entity);
		_ship=Piece("Horizon zipp",1,Vector2.Zero,new(58,37),Paper,15).Entity;
		_hull=Mode==0?5:3;
		StartSweep();
	}
	private void StartSweep()
	{
		_wave++; _time=0; _grace=1;
		for(int i=0;i<_settlers.Length;i++)
		{
			var c=_settlers[i];c.Point=new(-1600+i*530,-206);c.State=0;c.Art.SetVisible(true);c.Dot.SetVisible(true);
		}
		for(int i=0;i<_drones.Length;i++)
		{
			var d=_drones[i];d.Live=i<4+_wave*2;d.Carry=false;d.Target=-1;
			d.Point=new(Wrap(381+i*321,Extent),158-i%3*50);d.Art.SetVisible(d.Live);d.Dot.SetVisible(d.Live);
		}
		foreach(var b in _shots){b.Age=0;b.Art.SetVisible(false);}
		Hud();
	}
	private float Delta(float x,float origin)=>Wrap(x-origin,Extent);
	private void Put(Entity art,Vector2 point) => art.Transform.Position=new(_position.X+Delta(point.X,_position.X),point.Y);
	private static Vector2 Radar(Vector2 p)=>new(p.X/Extent*191,231+(p.Y+225)*0.072f);
	protected override void Simulate()
	{
		_time+=Step;_firing-=Step;_grace-=Step;
		Vector2 thrust=Drive();
		if(thrust.X!=0) _frozenDir=Math.Sign(thrust.X);
		_velocity.X=MoveTowards(_velocity.X,thrust.X*(525+Mode*40),1600*Step);
		_velocity.Y=MoveTowards(_velocity.Y,thrust.Y*298,1150*Step);
		_position+=_velocity*Step;_position.Y=Math.Clamp(_position.Y,-184,202);
		float wrap=Wrap(_position.X,Extent);if(wrap!=_position.X){_position.X=wrap;_wraps++;}
		_camera.Transform.Position=new(_position.X,0);
		_ship.Transform.Position=_position;
		_ship.Transform.Rotation=_frozenDir* -90;
		_radarShip.Transform.Position=Radar(_position);
		for(int i=0;i<_terrain.Length;i++) Put(_terrain[i],new(-1824+i*112,-244+i%5*5));
		if(Fire&&_firing<=0)
		{
			foreach(var b in _shots)
			{
				if(b.Age>0) continue;
				b.Age=0.82f;b.Speed=_frozenDir*1120;b.Point=new(Wrap(_position.X+_frozenDir*31,Extent),_position.Y);
				b.Art.SetVisible(true);_firing=0.17f;Sound("Tap",0.3f);break;
			}
		}
		foreach(var d in _drones)
		{
			if(!d.Live) continue;
			if(d.Target<0 && _time>0.5f+d.Index*0.37f)
			{
				int choice=d.Index%_settlers.Length;
				if(_settlers[choice].State==0 && !Array.Exists(_drones,e=>e.Live&&e.Target==choice)) d.Target=choice;
			}
			Vector2 steer=d.Target<0?new(IntegrateX(_position.X,d.Point.X),Math.Clamp(_position.Y-d.Point.Y,-110,110)):Vector2.Zero;
			if(d.Target>=0)
			{
				var c=_settlers[d.Target];
				if(!d.Carry)
				{
					steer=new(IntegrateX(c.Point.X,d.Point.X),Math.Clamp(c.Point.Y-d.Point.Y,-86,86));
					if(MathF.Abs(Delta(c.Point.X,d.Point.X))<22&&MathF.Abs(c.Point.Y-d.Point.Y)<29){d.Carry=true;c.State=1;_abductions++;Sound("Start",0.44f);}
				}
				if(d.Carry)
				{
					steer=new(MathF.Sin(_time*3+d.Index)*37,145);
					c.Point=d.Point-new Vector2(0,24);
					if(d.Point.Y>225){c.State=3;c.Dot.SetVisible(false);c.Art.SetVisible(false);_lost++;d.Target=-1;d.Carry=false;Hud();}
				}
			}
			d.Point+=steer*Step;d.Point.X=Wrap(d.Point.X,Extent);
			Put(d.Art,d.Point);d.Dot.Transform.Position=Radar(d.Point);
			if(_grace<=0&&new Vector2(Delta(d.Point.X,_position.X),d.Point.Y-_position.Y).LengthSquared()<29*29)
			{_hull--;_grace=1.1f;Sound("Miss");Hud();if(_hull==0){Finish("PATROL LOST");return;}}
		}
		foreach(var b in _shots)
		{
			if(b.Age<=0) continue;
			b.Age-=Step;b.Point.X=Wrap(b.Point.X+b.Speed*Step,Extent);
			foreach(var d in _drones)
			{
				if(!d.Live||MathF.Abs(Delta(b.Point.X,d.Point.X))>27||MathF.Abs(b.Point.Y-d.Point.Y)>19) continue;
				b.Age=0; d.Live=false; d.Art.SetVisible(false);d.Dot.SetVisible(false);_hits++;
				if(d.Carry){var c=_settlers[d.Target];c.State=2;}
				Sound("Break",0.62f);Hud();break;
			}
			if(b.Age<=0)b.Art.SetVisible(false);else Put(b.Art,b.Point);
		}
		foreach(var c in _settlers)
		{
			if(c.State==3) continue;
			if(c.State==2)
			{
				c.Point.Y=Math.Max(-206,c.Point.Y-182*Step);
				if(MathF.Abs(Delta(c.Point.X,_position.X))<33&&MathF.Abs(c.Point.Y-_position.Y)<34)
				{c.State=3;c.Art.SetVisible(false);c.Dot.SetVisible(false);_saved++;Sound("Clear");Hud();continue;}
				if(c.Point.Y==-206)c.State=0;
			}
			Put(c.Art,c.Point);c.Dot.Transform.Position=Radar(c.Point);
		}
		if(!Array.Exists(_drones,d=>d.Live))
		{if(_wave==3)Finish("HORIZON SECURED");else StartSweep();}
	}
	private float IntegrateX(float target,float origin)=>Math.Clamp(Delta(target,origin)*1.4f,-145,145);
	private void Hud(){Status(0,$"LOOP {_wave}/3  HULL {_hull}");Status(1,$"RAIDERS HIT {_hits:00}");Status(2,$"SAVED {_saved} / LOST {_lost}");}
	protected override object Snapshot()=>new{Wave=_wave,Wrapped=_wraps,Saved=_saved,Lost=_lost,Abductions=_abductions,Hits=_hits,X=_position.X,Camera=_view.ViewPosition.X};
}
