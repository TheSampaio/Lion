using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class CaveDiver : TierFiveGame
{
	private const int W=62,H=14,RockLayer=19;
	private const float Tile=41;
	private static readonly Vector2 Origin=new(-575,-305);
	private sealed record RunRecord(int Best,int Furthest,int Runs,int Seed);
	private sealed class Find(SpriteRenderer sprite)
	{
		public readonly SpriteRenderer Sprite=sprite;
		public Vector2 At;
		public bool Open;
	}
	private sealed class Jar(SpriteRenderer sprite,RigidBody2D body)
	{
		public readonly SpriteRenderer Sprite=sprite;
		public readonly RigidBody2D Body=body;
		public bool Thrown;
	}
	private readonly bool[] _solid=new bool[W*H];
	private readonly List<Entity> _room=[];
	private readonly Find[] _gems=new Find[19];
	private readonly Jar[] _jars=new Jar[4];
	private readonly Vector2[] _danger=new Vector2[9];
	private readonly Entity[] _teeth=new Entity[9];
	private SpriteRenderer _miner=null!;
	private TextRenderer _message=null!,_caption=null!;
	private Entity _camera,_shop,_door;
	private Func<Vector2,bool> _blocked=null!;
	private Vector2 _center,_velocity;
	private int _depth,_seed,_gold=23,_health,_record,_runs,_farthest,_held=-1,_facing=1,_treasure,_picked,_throws,_purchases,_jumps,_lost,_records;
	private float _time,_hint,_protected;
	private bool _ground,_written;

	protected override string Title=>"Cave Diver";
	protected override string Subtitle=>"THE AGATE UNDERCURRENT";
	protected override string Brief=>"ENTER FOUR GENERATED GROTTOES / BUY SUPPLIES / PROTECT ONE RUN";
	protected override string Controls=>"A D RUN   SPACE JUMP   X GRAB / TOSS   F BUY   E EXIT";
	protected override string[] Modes=>["FRESH EXPEDITION","LEDGER SEED"];
	protected override Vector3 Accent=>new(1,0.82f,0.49f);
	protected override Vector3 Secondary=>new(0.51f,0.84f,0.70f);
	private static Vector2 Point(int x,int y)=>Origin+new Vector2(x+0.5f,y+0.5f)*Tile;
	private int CellX(float world)=>(int)MathF.Floor((world-Origin.X)/Tile);
	private int CellY(float world)=>(int)MathF.Floor((world-Origin.Y)/Tile);

	protected override void Build()
	{
		_camera=AttachInterfaceToCamera();ShadeHud(_camera);
		var scene=World;
		scene.Gravity=new(0,-15);
		_blocked=Blocked;
		_miner=Piece("Agate diver",1,Vector2.Zero,new(49,55),Paper,21);
		_shop=Piece("Supply counter",2,new(-226,-149),new(78,74),Secondary,10).Entity;
		_door=Piece("Agate lift",2,new(1810,-151),new(56,99),Accent,12).Entity;
		_caption=CameraLabel(_camera,"Run seed","",0,255,16,Accent);
		_message=CameraLabel(_camera,"Cave notice","",0,-270,15,Paper);
		for(int i=0;i<_gems.Length;i++)_gems[i]=new(Piece("Agate treasure",0,Vector2.Zero,new(23),Accent,15));
		for(int i=0;i<_teeth.Length;i++)_teeth[i]=Rect("Cave vent",0,0,37,9,new(1,0.47f,0.39f),12).Entity;
		for(int i=0;i<_jars.Length;i++)
		{
			var item=Piece("Supply pod",0,Vector2.Zero,new(29),Secondary,19);
			var body=item.Entity.AddComponent<RigidBody2D>(value=>value.Configure(BodyType.Dynamic,true));
			item.Entity.AddComponent<CircleCollider2D>(circle=>{circle.Configure(12,friction:0.22f,restitution:0.39f);circle.CollidesWith=1u<<RockLayer;});
			_jars[i]=new(item,body);
		}
		var old=LoadProfile<RunRecord>("CaveDiver","expeditions.json");
		if(old is {Best:>=0,Furthest:>=0,Runs:>=0})
		{
			_record=old.Best;_runs=old.Runs;_farthest=old.Furthest;
		}
		_seed=Mode==1?(old?.Seed??49241):49241+_runs*7919;
		_health=5;
		OpenCave();
	}
	private void OpenCave()
	{
		_depth++;_time=0;_held=-1;_protected=0.8f;_center=new(-397,-151);_velocity=Vector2.Zero;
		foreach(var element in _room)element.Destroy();
		_room.Clear();Array.Clear(_solid);
		var random=new Random(unchecked(_seed+_depth*493));
		for(int x=0;x<W;x++)
		{
			bool gap=x>23&&x<W-4&&(x+_depth*4)%12 is 0 or 1 or 2;
			if(!gap) for(int y=0;y<3;y++)_solid[y*W+x]=true;
		}
		for(int i=0;i<16;i++)
		{
			int start=13+i*3+random.Next(0,3),row=5+i%4;
			for(int x=start;x<Math.Min(W-1,start+3+i%4);x++)_solid[row*W+x]=true;
		}
		_room.AddRange(SolidTilemap.CreateColliders(World,_solid,W,H,Origin,new(Tile),RockLayer,1u));
		foreach(var region in SolidTilemap.Merge(_solid,W,H))
		{
			Vector2 center=region.Center(Origin,new(Tile));Vector2 size=region.Size(new(Tile));
			var basis=Rect("Agate stone body",center.X,center.Y,size.X,size.Y,new(0.29f,0.21f,0.25f),3);
			_room.Add(basis.Entity);
			for(int x=region.X;x<region.X+region.Width;x++)
			{
				Vector2 tile=Point(x,region.Y+region.Height-1);
				_room.Add(Piece("Agate face",2,tile,new(Tile,Tile),Secondary*(0.40f+x%5*0.07f),5).Entity);
			}
		}
		for(int i=0;i<_gems.Length;i++)
		{
			var gem=_gems[i];float x=i==0?-291:-108+i*96;
			int col=CellX(x);
			int row=i<3?3:random.Next(3,8);
			gem.At=new(x,Point(col,row).Y);gem.Open=true;Paint(gem.Sprite,gem.At,Accent);
		}
		for(int i=0;i<_jars.Length;i++)
		{
			var at=new Vector2(i==0?-334:90+i*287,-148);
			_jars[i].Body.SetPosition(at);_jars[i].Body.LinearVelocity=Vector2.Zero;
			_jars[i].Thrown=false;_jars[i].Sprite.Entity.SetVisible(true);
		}
		for(int i=0;i<_teeth.Length;i++)
		{
			int x=21+i*4;
			while(x<W-3&&!_solid[2*W+x])x++;
			_danger[i]=new(Point(x,3).X,-171);
			_teeth[i].Transform.Position=_danger[i];
		}
		_caption.Text=$"SEED {_seed}   BEST {_record:000}";
		Notice("SUPPLIES AT THE GREEN COUNTER");
	}
	private bool Blocked(Vector2 p)
	{
		int x=CellX(p.X),y=CellY(p.Y);
		if(x<0||x>=W)return true;
		return (uint)y<H&&_solid[y*W+x];
	}
	protected override void Simulate()
	{
		_time+=Step;_protected-=Step;_hint-=Step;
		float direction=Drive().X;
		_velocity.X=MoveTowards(_velocity.X,direction*307,1540*Step);
		if(direction!=0)_facing=Math.Sign(direction);
		if(Edge(32)&&_ground){_velocity.Y=565;_ground=false;_jumps++;Sound("Tap",0.31f);}
		_velocity.Y=Math.Max(-1000,_velocity.Y-1110*Step);
		_center=MoveGrid(_center,ref _velocity,Step,new(13,20),_blocked,out _ground);
		_miner.Entity.Transform.Position=_center;_miner.FlipX=_facing<0;
		_camera.Transform.Position=new(Math.Clamp(_center.X+224,0,1644),0);
		if(Edge(88))HandlePod();
		if(_held>=0)
		{
			_jars[_held].Body.SetPosition(_center+new Vector2(_facing*28,17));
			_jars[_held].Body.LinearVelocity=Vector2.Zero;
		}
		foreach(var gem in _gems)
		{
			if(!gem.Open||!Near(gem.At,_center,36))continue;
			gem.Open=false;gem.Sprite.Entity.SetVisible(false);_gold+=11;_treasure++;Sound("Start",0.35f);
		}
		for(int i=0;i<_teeth.Length;i++)
		{
			bool live=(_time+i*0.27f)%2.36f>1.05f;
			_teeth[i].SetVisible(live);
			if(live&&_protected<=0&&Near(_center,_danger[i]+new Vector2(0,13),31))
			{
				_health--;_protected=1.09f;_velocity.Y=300;Sound("Miss");
			}
			if(live&&_jars.Any(item=>item.Thrown&&Near(item.Sprite.Entity.Transform.Position,_danger[i],27)))
				_teeth[i].SetVisible(false);
		}
		if(Edge(70)&&Near(_center,new(-226,-146),95))
		{
			if(_gold>=14)
			{
				_gold-=14;_health=Math.Min(7,_health+2);_purchases++;Notice("SUPPLY KIT PURCHASED");Sound("Clear");
			}
			else Notice("SUPPLY KIT COSTS 14");
		}
		if(Edge(69)&&_center.X>1760&&_center.X<1882)
		{
			if(_depth==4){Record();Finish("AGATE EXPEDITION COMPLETE");}
			else { Sound("Clear");OpenCave(); }
		}
		if(_health<=0||_center.Y<-377)
		{
			_lost++;Record();Finish("EXPEDITION LOST");
		}
		if(_hint<=0)_message.Text="";
		Status(0,$"GROTTO {_depth}/4   HEART {_health}");
		Status(1,$"GOLD {_gold:000}   FINDS {_treasure:00}");
		Status(2,_held>=0?"POD HELD":"ONE EXPEDITION");
	}
	private void HandlePod()
	{
		if(_held>=0)
		{
			var jar=_jars[_held];jar.Body.LinearVelocity=new(_facing*463,291);jar.Thrown=true;
			_held=-1;_throws++;Notice("POD THROWN");Sound("Tap",0.34f);return;
		}
		for(int i=0;i<_jars.Length;i++)
		{
			if(!Near(_jars[i].Sprite.Entity.Transform.Position,_center,61))continue;
			_held=i;_picked++;Notice("SUPPLY POD GRABBED");Sound("Hit",0.21f);return;
		}
	}
	private void Record()
	{
		if(_written)return;
		_written=true;
		if(SaveProfile("CaveDiver","expeditions.json",new RunRecord(Math.Max(_record,_gold),Math.Max(_farthest,_depth),_runs+1,_seed)))_records++;
	}
	private void Notice(string text){_hint=2.2f;_message.Text=text;}
	protected override object Snapshot()=>new { Cave=_depth,Seed=_seed,X=_center.X,Gold=_gold,Found=_treasure,Picked=_picked,Thrown=_throws,Shop=_purchases,Jumps=_jumps,Lost=_lost,Records=_records,Colliders=_room.Count };
}
