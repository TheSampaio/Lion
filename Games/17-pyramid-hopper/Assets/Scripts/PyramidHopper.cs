using Lion.Engine;
using System.Numerics;

namespace LionArcade;

public sealed class PyramidHopper : TierTwoGame
{
	private const int Max=8;
	private readonly SpriteRenderer[] _cubes=new SpriteRenderer[Max*(Max+1)/2];
	private readonly int[] _painted=new int[Max*(Max+1)/2];
	private readonly Entity[] _rivals=new Entity[2];
	private readonly Vector2[] _enemyCell=[new(0,3),new(3,0)];
	private Entity _hopper;
	private Vector2 _cell,_from,_to;
	private float _jump,_safe,_enemies;
	private bool _hopping;
	private int _height,_phase,_left,_lives,_hops,_changed,_falls;
	protected override string Title=>"Pyramid Hopper";
	protected override string Subtitle=>"PRISM RELAY STEPS";
	protected override string Brief=>"COLOR THE STEPS / WATCH THE EDGE";
	protected override string Controls=>"W NW   D NE   S SE   A SW   ARROWS ALSO";
	protected override string[] Modes=>["PRISM / 5 CHANCES","SPECTRUM / 3 CHANCES"];
	protected override Vector3 Accent=>new(0.94f,0.52f,0.90f);
	protected override Vector3 Secondary=>new(0.44f,0.87f,0.98f);
	private static Vector2 Project(Vector2 p)=>new((p.X-p.Y)*50,208-(p.X+p.Y)*59);
	private static int Id(int x,int y)=>(x+y)*(x+y+1)/2+x;
	private bool Legal(Vector2 p)=>p.X>=0&&p.Y>=0&&p.X+p.Y<_height;
	protected override void Build()
	{
		for(int row=0;row<Max;row++)
		for(int x=0;x<=row;x++)
		{
			var p=new Vector2(x,row-x);
			_cubes[Id(x,row-x)]=Piece("Prism step",2,Project(p)-new Vector2(0,20),new(104,80),Secondary,4+row*4);
		}
		_hopper=Piece("Prism courier",1,Vector2.Zero,new(42),Paper,36).Entity;
		for(int i=0;i<2;i++) _rivals[i]=Piece("Prism moth",3,Vector2.Zero,new(39),i==0?Accent:Secondary,34).Entity;
		_lives=Mode==0?5:3; StartPyramid();
	}
	private void StartPyramid()
	{
		_phase++; _height=5+_phase;
		_left=_height*(_height+1)/2;
		Array.Clear(_painted);
		for(int i=0;i<_cubes.Length;i++){_cubes[i].Entity.SetVisible(i<_left);_cubes[i].SetColor(Secondary*0.62f);}
		_enemyCell[0]=new(0,_height-2);_enemyCell[1]=new(_height-2,0);
		Reset(); Land(); Hud();
	}
	private void Reset()
	{
		_cell=Vector2.Zero; _hopping=false; _safe=1.4f; _enemies=0.65f;
		_hopper.Transform.Position=Project(_cell)+new Vector2(0,19);
		for(int i=0;i<2;i++) _rivals[i].Transform.Position=Project(_enemyCell[i])+new Vector2(0,19);
	}
	protected override void Simulate()
	{
		_safe-=Step;
		if(_hopping)
		{
			_jump+=Step;
			float t=Math.Min(1,_jump/0.22f);
			_hopper.Transform.Position=Project(Vector2.Lerp(_from,_to,t))+new Vector2(0,19+MathF.Sin(t*MathF.PI)*39);
			if(t<1) return;
			_hopping=false;_cell=_to;
			if(!Legal(_cell)){Lose();return;}
			Land();
		}
		if((_enemies-=Step)<=0)
		{
			_enemies=Math.Max(0.46f,1.05f-_phase*0.11f-Mode*0.12f);
			for(int i=0;i<2;i++)
			{
				Vector2 e=_enemyCell[i];
				Vector2 target=i==0?_cell:new(_height-2,0);
				Vector2 dx=new(Math.Sign(target.X-e.X),0),dy=new(0,Math.Sign(target.Y-e.Y));
				Vector2 next=e+(_phase%2==i?dx:dy);
				if(next==e||!Legal(next)) next=e+(_phase%2==i?dy:dx);
				if(Legal(next)) _enemyCell[i]=next;
				_rivals[i].Transform.Position=Project(_enemyCell[i])+new Vector2(0,19);
			}
		}
		if(_safe<=0&&(_cell==_enemyCell[0]||_cell==_enemyCell[1])){Lose();return;}
		Vector2 move=Drive();
		Vector2 delta=move.Y!=0 ? new(-Math.Sign(move.Y),0) : new(0,-Math.Sign(move.X));
		if(delta==Vector2.Zero) return;
		_from=_cell;_to=_cell+delta;_jump=0;_hopping=true;_hops++;Sound("Tap",0.34f);
	}
	private void Land()
	{
		int index=Id((int)_cell.X,(int)_cell.Y), target=_phase==1?1:2;
		if(_painted[index]<target)
		{
			_painted[index]++;_changed++;_cubes[index].SetColor(_painted[index]==target?Accent:new(0.84f,0.66f,0.52f));
			if(_painted[index]==target)_left--;
			Sound("Hit",0.4f);Hud();
		}
		if(_left==0){if(_phase==3)Finish("PRISMS ALIGNED");else StartPyramid();}
	}
	private void Lose()
	{
		_lives--;_falls++;Sound("Miss");Hud();
		if(_lives==0)Finish("RELAY LOST");else Reset();
	}
	private void Hud()
	{
		Status(0,$"RELAY {_phase} / 3   LIVES {_lives}"); Status(1,$"TUNED {_changed:00}"); Status(2,$"UNTUNED {_left:00}");
	}
	protected override object Snapshot()=>new{Phase=_phase,Changes=_changed,Hops=_hops,Falls=_falls,Left=_left,X=_cell.X,Y=_cell.Y};
}
