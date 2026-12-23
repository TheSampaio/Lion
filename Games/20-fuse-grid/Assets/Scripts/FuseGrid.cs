using Lion.Engine;
using System.Numerics;

namespace LionArcade;

public sealed class FuseGrid : TierTwoGame
{
	private const int W=15,H=11;
	private readonly byte[] _wall=new byte[W*H];
	private readonly SpriteRenderer[] _tiles=new SpriteRenderer[W*H],_flame=new SpriteRenderer[W*H];
	private readonly float[] _heat=new float[W*H];
	private readonly Pilot[] _pilots=new Pilot[4];
	private readonly List<Charge> _charges=new(16);
	private readonly Queue<Charge> _chain=new(16);
	private readonly int[] _wins=new int[4];
	private readonly Random _random=new(2069);
	private static readonly int[] Homes=[W+1,W+13,9*W+1,9*W+13];
	private static readonly int[][] Keys=[[65,68,87,83,32],[263,262,265,264,257],[74,76,73,75,85],[70,72,84,71,89]];
	private static readonly Vector3[] Colors=[new(1,0.66f,0.38f),new(0.52f,0.86f,1),new(0.82f,0.57f,1),new(0.62f,0.98f,0.61f)];
	private sealed class Pilot(Entity entity){public readonly Entity Art=entity;public int Cell;public float Ready;public bool Live;public int MineCount;}
	private sealed class Charge(Entity entity,int cell,int owner){public readonly Entity Art=entity;public readonly int Cell=cell,Owner=owner;public float Fuse=2.1f;public bool Queued;}
	private int _round,_dropped,_burst,_chains,_blocks,_last=-1;
	private float _delay;
	protected override string Title=>"Fuse Grid";
	protected override string Subtitle=>"PLASMA LAB TOURNAMENT";
	protected override string Brief=>"PLAN YOUR EXIT / FUSE CHAINS CLEAR THE LAB";
	protected override string Controls=>Mode==0?"WASD MOVE   SPACE DROP":"WASD SPACE   ARROWS ENTER   IJKL U   TFGH Y";
	protected override string[] Modes=>["SOLO / 3 DRONES","LOCAL / 2 PILOTS","LOCAL / 4 PILOTS"];
	protected override Vector3 Accent=>Colors[0];
	protected override Vector3 Secondary=>Colors[1];
	private static Vector2 Point(int cell)=>new((cell%W-7)*47,(5-cell/W)*42);
	protected override void Build()
	{
		Rect("Lab floor",0,0,W*47+13,H*42+13,Secondary*0.24f,0);
		for(int i=0;i<_tiles.Length;i++)
		{
			_tiles[i]=Piece("Lab grid tile",2,Point(i),new(46,41),Dim,4);
			_flame[i]=Piece("Plasma afterglow",0,Point(i),new(38,35),Accent,10);
			_flame[i].Entity.SetVisible(false);
		}
		for(int i=0;i<_pilots.Length;i++)_pilots[i]=new(Piece("Lab runner",1,Point(Homes[i]),new(34),Colors[i],14).Entity);
		NextRound();
	}
	private void NextRound()
	{
		_round++;_delay=0;_last=-1;
		foreach(var charge in _charges) charge.Art.Destroy();_charges.Clear();_chain.Clear();
		Array.Clear(_heat);
		for(int i=0;i<_wall.Length;i++)
		{
			int x=i%W,y=i/W;
			bool safe=Array.Exists(Homes,home=>Math.Abs(home%W-x)+Math.Abs(home/W-y)<3);
			_wall[i]=(byte)(x==0||x==W-1||y==0||y==H-1||x%2==0&&y%2==0?2:!safe&&(x*13+y*11+x*y*3+_round*5)%9<5?1:0);
			_flame[i].Entity.SetVisible(false); Tile(i);
		}
		for(int i=0;i<_pilots.Length;i++)
		{
			var p=_pilots[i];p.Cell=Homes[i];p.Ready=0;p.MineCount=0;p.Live=Mode!=1||i<2;
			p.Art.SetVisible(p.Live);p.Art.Transform.Position=Point(p.Cell);
		}
		Hud();
	}
	private void Tile(int i)=>_tiles[i].SetColor(_wall[i] switch{2=>new(0.22f,0.36f,0.48f),1=>Accent*0.62f,_=>new(0.10f,0.16f,0.22f)});
	protected override void Simulate()
	{
		if(_delay>0){if((_delay-=Step)<=0){if(_last>=0&&_wins[_last]==3)Finish($"PILOT {_last+1} WINS");else NextRound();}return;}
		for(int i=0;i<_heat.Length;i++)
			if(_heat[i]>0&&(_heat[i]-=Step)<=0)_flame[i].Entity.SetVisible(false);
		for(int i=0;i<_pilots.Length;i++)
		{
			var p=_pilots[i]; if(!p.Live) continue;
			if(Mode==0&&i>0) MoveDrone(p,i);
			else
			{
				var keys=Keys[i];
				int dy=(Key(keys[3])?1:0)-(Key(keys[2])?1:0),dx=dy==0?(Key(keys[1])?1:0)-(Key(keys[0])?1:0):0;
				p.Ready-=Step;
				if((dx!=0||dy!=0)&&p.Ready<=0) Move(p,dy*W+dx);
				if(Edge(keys[4])) Drop(p,i);
			}
		}
		foreach(var charge in _charges) if((charge.Fuse-=Step)<=0) Enqueue(charge,false);
		while(_chain.TryDequeue(out var charge))
		{
			_charges.Remove(charge); charge.Art.Destroy();_pilots[charge.Owner].MineCount--;_burst++;
			Light(charge.Cell);
			ReadOnlySpan<int> directions=[-1,1,-W,W];
			foreach(int direction in directions)
			for(int distance=1;distance<=3;distance++)
			{
				int target=charge.Cell+direction*distance;
				if(_wall[target]==2) break;
				bool crate=_wall[target]==1;Light(target);
				if(crate){_wall[target]=0;_blocks++;Tile(target);break;}
			}
			Sound("Break",0.53f);
		}
		int survivors=0,winner=-1;
		for(int i=0;i<_pilots.Length;i++)
		{
			var p=_pilots[i];
			if(!p.Live) continue;
			if(_heat[p.Cell]>0){p.Live=false;p.Art.SetVisible(false);Sound("Miss");continue;}
			survivors++;winner=i;
		}
		if(survivors>1) return;
		_last=winner;_delay=1.4f;
		if(winner>=0)_wins[winner]++;
		Hud();
	}
	private void Light(int cell)
	{
		_heat[cell]=0.36f;_flame[cell].Entity.SetVisible(true);
		foreach(var other in _charges) if(other.Cell==cell)Enqueue(other,true);
	}
	private void Enqueue(Charge charge,bool link)
	{
		if(charge.Queued)return;
		charge.Queued=true;_chain.Enqueue(charge);if(link)_chains++;
	}
	private void Drop(Pilot p,int owner)
	{
		if(p.MineCount>=2||_charges.Exists(c=>c.Cell==p.Cell))return;
		var art=Piece("Plasma fuse",3,Point(p.Cell),new(30),Colors[owner],9).Entity;
		_charges.Add(new(art,p.Cell,owner)); p.MineCount++;_dropped++;Sound("Tap");
	}
	private bool Move(Pilot pilot,int delta)
	{
		pilot.Ready=0.145f;int next=pilot.Cell+delta;
		if(_wall[next]!=0||_charges.Exists(c=>c.Cell==next))return false;
		pilot.Cell=next;pilot.Art.Transform.Position=Point(next);return true;
	}
	private void MoveDrone(Pilot p,int index)
	{
		if((p.Ready-=Step)>0)return;
		int[] options=[1,-1,W,-W];
		int start=_random.Next(4);
		for(int i=0;i<4;i++)
		{
			int delta=options[(start+i)%4];
			int next=p.Cell+delta;
			if(_heat[next]>0||!Move(p,delta)) continue;
			break;
		}
		if(_round>1&&_random.Next(15)==0&&p.MineCount==0)Drop(p,index);
	}
	private void Hud(){Status(0,$"ROUND {_round} / FIRST TO 3");Status(1,$"{_wins[0]}   {_wins[1]}   {_wins[2]}   {_wins[3]}");Status(2,_last>=0?$"PILOT {_last+1} TAKES ROUND":"PLASMA LAB");}
	protected override object Snapshot()=>new{Round=_round,Dropped=_dropped,Blasts=_burst,Chains=_chains,Blocks=_blocks,Alive=_pilots.Count(p=>p.Live),Cell=_pilots[0].Cell};
}
