using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class Gridlock : TierFiveGame
{
	private const int Span=512;
	private static readonly Vector2[] Stations=[new(456,256),new(1280,-256),new(2304,768),new(3328,1280)];
	private sealed class Pedestrian(SpriteRenderer sprite,Vector2 home,int role)
	{
		public readonly SpriteRenderer Sprite=sprite;
		public readonly Vector2 Home=home;
		public readonly int Role=role;
	}
	private sealed class District(ChunkCoordinate grid)
	{
		public readonly ChunkCoordinate Grid=grid;
		public readonly List<Entity> Art=[];
		public readonly List<Pedestrian> People=[];
	}
	private ChunkWindow<District> _city=null!;
	private SpriteRenderer _runner=null!,_car=null!,_dropArrow=null!;
	private readonly SpriteRenderer[] _wardens=new SpriteRenderer[5];
	private readonly Vector2[] _wardensAt=new Vector2[5];
	private readonly Entity[] _minimap=new Entity[5];
	private TextRenderer _notice=null!,_region=null!;
	private Entity _camera,_signal;
	private Vector2 _position=new(-225,256),_velocity,_park=new(-191,256);
	private int _loaded,_retired,_windows,_rides,_dispatch,_alerts,_contacts,_crowd,_wanted,_hull=6,_clear;
	private float _time,_hint,_meter,_cooldown,_top;
	private bool _driving;

	protected override string Title=>"Gridlock";
	protected override string Subtitle=>"TIDELINE DISPATCH";
	protected override string Brief=>"TAKE A COURIER CART / LINK FOUR DEPOTS / KEEP YOUR CLEARANCE";
	protected override string Controls=>"WASD STEER / WALK   E BOARD   SPACE BRAKE   F DELIVER";
	protected override string[] Modes=>["NIGHT DISPATCH","STRICT PATROL"];
	protected override Vector3 Accent=>new(1,0.82f,0.51f);
	protected override Vector3 Secondary=>new(0.46f,0.90f,0.80f);

	protected override void Build()
	{
		_camera=AttachInterfaceToCamera();ShadeHud(_camera);
		_runner=Piece("Dock courier",1,_position,new(36),Paper,22);
		_car=Piece("Tide cart",3,_park,new(62,37),Secondary,21);
		_signal=Piece("Delivery marker",0,Stations[0],new(45,57),Accent,14).Entity;
		_dropArrow=Piece("Route direction",0,Vector2.Zero,new(18),Accent,49);
		_dropArrow.Entity.SetParent(_camera,false);
		_notice=CameraLabel(_camera,"Dispatch notice","",0,-267,16,Accent);
		_region=CameraLabel(_camera,"District label","",0,257,14,Secondary);
		for(int i=0;i<_wardens.Length;i++)
		{
			_wardens[i]=Piece("Traffic reserve",3,Vector2.Zero,new(57,33),new(1,0.56f,0.50f),23);
			_wardens[i].Entity.SetVisible(false);
		}
		Rect("Dispatch chart",484,183,176,91,new(0.066f,0.13f,0.17f),42).Entity.SetParent(_camera,false);
		for(int i=0;i<_minimap.Length;i++)
			_minimap[i]=Rect("Dispatch radar marker",484,183,7,7,i==0?Paper:i==1?Accent:Secondary,45).Entity;
		foreach(var marker in _minimap) marker.SetParent(_camera,false);
		_city=new(CreateDistrict,ReleaseDistrict);
		UpdateWindow();
		Notice("E BOARD THE TIDE CART");
	}
	private District CreateDistrict(ChunkCoordinate cell)
	{
		var district=new District(cell);
		Vector2 corner=new(cell.X*Span,cell.Y*Span);
		Vector2 center=corner+new Vector2(Span/2);
		district.Art.Add(Rect("District ground",center.X,center.Y,Span,Span,new(0.15f,0.19f,0.23f),1).Entity);
		district.Art.Add(Rect("Eastbound avenue",center.X,center.Y,Span,113,new(0.105f,0.122f,0.16f),5).Entity);
		district.Art.Add(Rect("Northbound avenue",center.X,center.Y,113,Span,new(0.105f,0.122f,0.16f),5).Entity);
		for(int i=0;i<7;i++)
		{
			district.Art.Add(Rect("Dash road marking",corner.X+35+i*72,center.Y,35,3,Accent*0.46f,8).Entity);
			district.Art.Add(Rect("Dash center marking",center.X,corner.Y+35+i*72,3,35,Accent*0.46f,8).Entity);
		}
		int seed=unchecked(cell.X*932759+cell.Y*104743+4803);
		var random=new Random(seed);
		for(int i=0;i<4;i++)
		{
			Vector2 at=center+new Vector2(i%2==0?-163:163,i<2?-164:164);
			Vector3 tint=new(0.40f+random.NextSingle()*0.17f,0.54f+random.NextSingle()*0.18f,0.63f+random.NextSingle()*0.15f);
			district.Art.Add(Rect("Block curb",at.X,at.Y,191,190,Secondary*0.31f,3).Entity);
			district.Art.Add(Rect("Roof shadow",at.X+7,at.Y-10,156,149,new(0.045f,0.073f,0.102f),9).Entity);
			district.Art.Add(Piece("District rooftop",2,at,new(149+random.Next(-9,11),140),tint,10).Entity);
			for(int j=0;j<4;j++)
				district.Art.Add(Rect("Window row",at.X-48+j*31,at.Y-43,12,5,Accent*0.58f,11).Entity);
		}
		for(int i=0;i<8;i++)
		{
			Vector2 at=corner+new Vector2(i%2==0?32+i*49:(i%3==0?184:318),i%2==0?(i%3==0?184:318):51+i*53);
			var sprite=Piece(i==7?"Commuter cart":"Dock pedestrian",i==7?3:1,at,i==7?new(49,29):new(19),i%2==0?Accent:Secondary,17);
			district.People.Add(new(sprite,at,i));district.Art.Add(sprite.Entity);
		}
		_loaded++;
		return district;
	}
	private void ReleaseDistrict(District district)
	{
		foreach(var entity in district.Art) entity.Destroy();
		_retired++;
	}
	private void UpdateWindow()
	{
		var grid=ChunkCoordinate.FromCell((int)MathF.Floor(_position.X),(int)MathF.Floor(_position.Y),Span);
		if(!_city.Move(grid,1))return;
		_windows++;_region.Text=$"DISTRICT {grid.X:+00;-00;00} / {grid.Y:+00;-00;00}";
	}
	private static bool Roof(Vector2 p)
	{
		float cx=p.X-MathF.Floor(p.X/Span)*Span-Span/2f,cy=p.Y-MathF.Floor(p.Y/Span)*Span-Span/2f;
		return MathF.Abs(cx) is >91 and <231&&MathF.Abs(cy) is >92 and <234;
	}
	protected override void Simulate()
	{
		_time+=Step;_hint-=Step;_cooldown-=Step;
		var drive=Unit(Drive());
		if(Edge(69)&&(_driving&&_velocity.Length()<175 || !_driving&&Near(_position,_park,57)))
		{
			_driving=!_driving;
			if(_driving) { _rides++;_position=_park;Notice("TIDE CART BOARDED"); }
			else { _park=_position;_position+=new Vector2(0,24);Notice("COURIER ON FOOT"); }
			Sound("Start",0.37f);
		}
		if(_driving)
		{
			Vector2 target=drive*(Fire?115:536);
			float grip=Fire?2200:858;
			_velocity=new(MoveTowards(_velocity.X,target.X,grip*Step),MoveTowards(_velocity.Y,target.Y,grip*Step));
		}
		else _velocity=drive*232;
		Vector2 tryX=_position+new Vector2(_velocity.X*Step,0);
		Vector2 tryY=_position+new Vector2(0,_velocity.Y*Step);
		if(!Roof(tryX))_position.X=tryX.X; else { if(Math.Abs(_velocity.X)>190)_contacts++;_velocity.X*=-0.19f; }
		tryY.X=_position.X;
		if(!Roof(tryY))_position.Y=tryY.Y; else { if(Math.Abs(_velocity.Y)>190)_contacts++;_velocity.Y*=-0.19f; }
		float speed=_velocity.Length();_top=Math.Max(_top,speed);
		UpdateWindow();
		_camera.Transform.Position=Vector2.Lerp(_camera.Transform.Position,_position+_velocity*0.16f,7*Step);
		_runner.Entity.SetVisible(!_driving);_runner.Entity.Transform.Position=_position;
		if(_driving)_park=_position;
		_car.Entity.Transform.Position=_park;
		if(_driving&&speed>10)_car.Entity.Transform.Rotation=MathF.Atan2(_velocity.Y,_velocity.X)*180/MathF.PI;
		_crowd=0;
		foreach(var pair in _city.Active)
		foreach(var walker in pair.Value.People)
		{
			Vector2 at=walker.Home;
			if(walker.Role==7) at.X=pair.Key.X*Span+_time*73%Span;
			else if(walker.Role%2==0)at.X+=MathF.Sin(_time*0.71f+walker.Role)*74;
			else at.Y+=MathF.Cos(_time*0.79f+walker.Role)*80;
			walker.Sprite.Entity.Transform.Position=at;
			_crowd++;
		}
		if(_driving&&speed>(Mode==1?275:337))_meter+=Step;
		else _meter=Math.Max(-2.9f,_meter-Step*0.56f);
		if(_meter>0.72f&&_wanted<5)
		{
			_meter=0;_wanted++;_alerts++;
			_wardensAt[_wanted-1]=_position-new Vector2(218+_wanted*21,0);
			Notice("TRAFFIC RESPONSE ACTIVE");Sound("Hit",0.28f);
		}
		if(_meter<-2.5f&&_wanted>0) { _meter=0;_wanted--;_clear++; }
		for(int i=0;i<_wardens.Length;i++)
		{
			bool chase=i<_wanted;_wardens[i].Entity.SetVisible(chase);
			if(!chase)continue;
			var heading=Unit(_position-_wardensAt[i]);
			_wardensAt[i]+=heading*((247+i*31)*Step);
			_wardens[i].Entity.Transform.State=new(){Position=_wardensAt[i],Rotation=MathF.Atan2(heading.Y,heading.X)*180/MathF.PI,Scale=Vector2.One};
			if(_cooldown<=0&&Near(_position,_wardensAt[i],28))
			{
				_hull--;_cooldown=1.35f;Notice("CLEARANCE CHECK");Sound("Miss");_velocity*=0.61f;
				if(_hull<=0){Finish("DISPATCH SUSPENDED");return;}
			}
		}
		var targetDepot=Stations[_dispatch];
		if(Edge(70))
		{
			if(Near(_position,targetDepot,100))
			{
				_dispatch++;_wanted=Math.Max(0,_wanted-1);_hull=Math.Min(6,_hull+1);Sound("Clear");
				if(_dispatch==Stations.Length){Finish("ALL DEPOTS SERVED");return;}
				targetDepot=Stations[_dispatch];Notice("CARGO ACCEPTED  NEXT DEPOT MARKED");
			}
			else Notice("APPROACH THE AMBER DEPOT");
		}
		_signal.Transform.Position=targetDepot;
		Vector2 arrow=Unit(targetDepot-_position);
		_dropArrow.Entity.Transform.Position=arrow*new Vector2(499,230);
		Vector2 offset=Vector2.Clamp((targetDepot-_position)/14,new(-77,-36),new(77,36));
		_minimap[0].Transform.Position=new(484,183);_minimap[1].Transform.Position=new Vector2(484,183)+offset;
		for(int i=2;i<_minimap.Length;i++)
		{
			bool show=i-2<_wanted;_minimap[i].SetVisible(show);
			if(show)_minimap[i].Transform.Position=new Vector2(484,183)+Vector2.Clamp((_wardensAt[i-2]-_position)/14,new(-77,-36),new(77,36));
		}
		if(_hint<=0)_notice.Text="";
		Status(0,$"DEPOT {_dispatch+1}/4   CART {_hull}");
		Status(1,$"SPEED {speed:000}   ALERT {_wanted}");
		Status(2,_driving?"COURIER CART":"ON FOOT");
	}
	private void Notice(string text){_hint=2.2f;_notice.Text=text;}
	protected override object Snapshot()=>new { X=_position.X,Y=_position.Y,Driving=_driving,Rides=_rides,Speed=_top,Active=_city.Count,Loads=_loaded,Retired=_retired,Windows=_windows,People=_crowd,Alerts=_alerts,Wanted=_wanted,Delivery=_dispatch,Checks=_contacts,Clearances=_clear };
}
