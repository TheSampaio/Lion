using Lion.Engine;
using System.Numerics;

namespace LionArcade;

public sealed class Burrow : TierTwoGame
{
	private const int W=25,H=15,RockCount=5;
	private readonly SpriteRenderer[] _dirt=new SpriteRenderer[W*H];
	private readonly bool[] _open=new bool[W*H];
	private readonly GridPathfinder _routes=new(W,H);
	private readonly List<Critter> _critters=new(9);
	private readonly Entity[] _rocks=new Entity[RockCount];
	private readonly int[] _stones=new int[RockCount];
	private Entity _miner,_hose;
	private int _cell,_faceX=1,_faceY,_depth,_lives,_dug,_popped,_falls,_stunned,_score;
	private float _walk,_hunting,_clock,_safe;
	private sealed record Critter(SpriteRenderer Art) { public int Cell; public float Pressure; }
	protected override string Title=>"Burrow";
	protected override string Subtitle=>"AMBER EARTHWORKS";
	protected override string Brief=>"CUT TUNNELS / PRESSURIZE THE TUNNEL PESTS";
	protected override string Controls=>"WASD DIG   HOLD SPACE TO PUMP";
	protected override string[] Modes=>["SOFT SOIL / 5 CREW","DEEP SEAM / 3 CREW"];
	protected override Vector3 Accent=>new(1,0.62f,0.36f);
	protected override Vector3 Secondary=>new(0.56f,0.90f,0.68f);
	private static Vector2 Point(int cell)=>new((cell%W-12)*39,(7-cell/W)*32);
	protected override void Build()
	{
		Rect("Cutaway frame",0,0,W*39+9,H*32+9,Accent*0.24f,-1);
		for(int i=0;i<_dirt.Length;i++)
			_dirt[i]=Piece("Clay stratum",2,Point(i),new(38,31),Dirt(i),3);
		_miner=Piece("Earthworks diver",1,Vector2.Zero,new(33),Paper,14).Entity;
		_hose=Rect("Air hose",0,0,54,4,Secondary,11).Entity;
		_hose.SetVisible(false);
		for(int i=0;i<RockCount;i++) _rocks[i]=Piece("Falling quartz",0,Vector2.Zero,new(33),Accent,9).Entity;
		_lives=Mode==0?5:3;
		BeginSeam();
	}
	private Vector3 Dirt(int cell)=>Accent*(0.29f+(cell/W%4)*0.073f+((cell*31)%17)*0.005f);
	private void BeginSeam()
	{
		_depth++; _cell=7*W+3; _safe=1.2f;
		for(int i=0;i<_dirt.Length;i++){_open[i]=false; _dirt[i].Entity.SetVisible(true);}
		for(int x=2;x<=13;x++) Carve(7*W+x,false);
		for(int y=4;y<=11;y++) Carve(y*W+13,false);
		for(int x=13;x<=20;x++) {Carve(4*W+x,false);Carve(11*W+x,false);}
		for(int i=0;i<RockCount;i++)
		{
			_stones[i]=(3+i%2)*W+6+i*3;
			_rocks[i].Transform.Position=Point(_stones[i]);
		}
		for(int i=0;i<2+_depth*2;i++)
		{
			int cell=(i%2==0?4:11)*W+14+i%6;
			var art=Piece("Mite",3,Point(cell),new(35,31),i%2==0?Secondary:Accent,12);
			_critters.Add(new(art){Cell=cell});
		}
		_miner.Transform.Position=Point(_cell);
		Hud();
	}
	private void Carve(int i,bool count)
	{
		if(_open[i]) return;
		_open[i]=true; _dirt[i].Entity.SetVisible(false);
		if(count) _dug++;
	}
	private static int Neighbor(int cell,int dx,int dy)
	{
		int x=cell%W+dx,y=cell/W+dy;
		return (uint)x<W&&(uint)y<H?y*W+x:cell;
	}
	protected override void Simulate()
	{
		Vector2 move=Drive();
		_safe-=Step; _walk-=Step;
		if(move!=Vector2.Zero && _walk<=0 && !Fire)
		{
			_faceX=Math.Sign(move.X); _faceY=_faceX!=0?0:-Math.Sign(move.Y);
			int next=Neighbor(_cell,_faceX,_faceY);
			if(!Array.Exists(_stones,s=>s==next)) { _cell=next; Carve(_cell,true); }
			_miner.Transform.Position=Point(_cell);
			_walk=0.13f; Sound("Tap",0.12f);
		}
		int front=Neighbor(_cell,_faceX,_faceY), far=Neighbor(front,_faceX,_faceY);
		bool air=Fire&&front!=_cell&&_open[front];
		_hose.SetVisible(air);
		if(air) _hose.Transform.State=new(){Position=Vector2.Lerp(Point(_cell),Point(far),0.45f),Rotation=_faceY==0?0:90,Scale=Vector2.One};
		bool hunt=(_hunting+=Step)>=Math.Max(0.16,0.36-_depth*0.034-Mode*0.045);
		if(hunt) _hunting=0;
		for(int i=_critters.Count-1;i>=0;i--)
		{
			var enemy=_critters[i];
			bool hit=air&&(enemy.Cell==front||enemy.Cell==far);
			if(hit && enemy.Pressure==0) _stunned++;
			enemy.Pressure=Math.Max(0,enemy.Pressure+(hit?Step:-Step*1.3f));
			enemy.Art.Entity.Transform.Scale=new(1+enemy.Pressure*0.8f);
			if(enemy.Pressure>=0.89f) { Remove(i,180); continue; }
			if(hunt&&enemy.Pressure==0)
			{
				int next=_routes.NextStep(_open,enemy.Cell,_cell);
				if(next>=0) enemy.Cell=next;
				enemy.Art.Entity.Transform.Position=Point(enemy.Cell);
			}
			if(enemy.Cell==_cell&&_safe<=0){Lose(); return;}
		}
		if((_clock+=Step)>=0.13f)
		{
			_clock=0;
			for(int i=0;i<RockCount;i++)
			{
				int next=_stones[i]+W;
				if(next>=W*H||!_open[next]||Array.Exists(_stones,stone=>stone==next)) continue;
				_stones[i]=next; _rocks[i].Transform.Position=Point(next); _falls++;
				for(int j=_critters.Count-1;j>=0;j--) if(_critters[j].Cell==next) Remove(j,350);
				if(next==_cell&&_safe<=0){Lose(); return;}
			}
		}
		if(_critters.Count==0){if(_depth==3) Finish("SEAMS CLEARED"); else BeginSeam();}
	}
	private void Remove(int i,int score)
	{
		_critters[i].Art.Entity.Destroy(); _critters.RemoveAt(i); _popped++; _score+=score; Sound("Break"); Hud();
	}
	private void Lose()
	{
		_lives--; Sound("Miss"); Hud();
		if(_lives==0){Finish("SHAFT CLOSED"); return;}
		_cell=7*W+3; _miner.Transform.Position=Point(_cell); _safe=1.3f;
	}
	private void Hud()
	{
		Status(0,$"SEAM {_depth} / 3   CREW {_lives}"); Status(1,$"SCORE {_score:00000}"); Status(2,$"MITES {_critters.Count:00}");
	}
	protected override object Snapshot()=>new{Depth=_depth,Cell=_cell,Dug=_dug,Popped=_popped,Falls=_falls,Pumped=_stunned,Lives=_lives,Remaining=_critters.Count};
}
