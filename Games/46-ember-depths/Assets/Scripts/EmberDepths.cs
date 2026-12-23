using System.Numerics;
using System.Text.Json;
using Lion.Engine;

namespace LionArcade;

public sealed class EmberDepths : TierFiveGame
{
	private const int W=23,H=19;
	private sealed record Relic(int Id,string Name,int Slot,int Force,int Value,int Tier);
	private sealed class Ember(SpriteRenderer sprite)
	{
		public readonly SpriteRenderer Sprite=sprite;
		public int Cell,Life;
		public float Hunt;
	}
	private sealed class Cache(SpriteRenderer sprite)
	{
		public readonly SpriteRenderer Sprite=sprite;
		public int Cell,Item;
		public bool Ready;
	}
	private readonly bool[] _room=new bool[W*H];
	private readonly SpriteRenderer[] _floor=new SpriteRenderer[W*H];
	private readonly Ember[] _horde=new Ember[38];
	private readonly Cache[] _drops=new Cache[36];
	private readonly List<int> _pack=[];
	private readonly int[] _equipped=[-1,-1,-1];
	private Relic[] _catalog=[];
	private SpriteRenderer _knight=null!;
	private TextRenderer _caption=null!,_message=null!,_inventory=null!;
	private Entity _camera,_portal,_merchant,_stash,_slash;
	private readonly GridPathfinder _paths=new(W,H);
	private Random _random=new(4639);
	private int _depth,_cell,_exit,_vital=18,_metal=27,_crystals=2,_selected,_entered,_swings,_hits,_looted,_equip,_vendors,_defeated,_ranks=1;
	private Vector2 _drawPosition,_facing=Vector2.UnitX;
	private float _step,_attack,_invulnerable,_hint,_swing,_time;
	private bool _bag;

	protected override string Title=>"Ember Depths";
	protected override string Subtitle=>"THE CINDER MARKET";
	protected override string Brief=>"TRADE AT THE CINDER MARKET / DELVE INTO FOUR GENERATED VAULTS";
	protected override string Controls=>"WASD STEP   SPACE CUT   E PORTAL / BUY   TAB PACK   Q SELECT";
	protected override string[] Modes=>["CINDER TRAIL","DARK FURNACE"];
	protected override Vector3 Accent=>new(1,0.68f,0.52f);
	protected override Vector3 Secondary=>new(0.73f,0.65f,1);

	private static Vector2 Iso(int cell)
	{
		int x=cell%W,y=cell/W;
		return new((x-y-2)*39,(x+y-22)*19);
	}
	private static int Depth(int cell)=>92-(cell%W+cell/W);

	protected override void Build()
	{
		_catalog=JsonSerializer.Deserialize<Relic[]>(Resources.ReadText("Data/Relics.json"))??throw new InvalidDataException("Missing relic catalog.");
		_camera=AttachInterfaceToCamera();
		ShadeHud(_camera);
		for(int i=0;i<_floor.Length;i++)
		{
			var tile=Sprite("Vault diamond","Art/Diamond.png",Iso(i),new(78,38),Depth(i)-60,Secondary);
			tile.Entity.Transform.Rotation=0;
			_floor[i]=tile;
		}
		_knight=Piece("Cinder delver",1,Vector2.Zero,new(53,61),Paper,90);
		_portal=Piece("Rune gateway",2,Vector2.Zero,new(57,79),Accent,76).Entity;
		_merchant=Piece("Cinder merchant",1,Vector2.Zero,new(49,57),Accent,82).Entity;
		_slash=Rect("Cut trail",0,0,56,7,Accent,95).Entity;
		for(int i=0;i<_horde.Length;i++) _horde[i]=new(Piece("Vault ember",3,Vector2.Zero,new(43),Secondary,80));
		for(int i=0;i<_drops.Length;i++) _drops[i]=new(Piece("Relic drop",0,Vector2.Zero,new(19),Accent,55));
		_caption=CameraLabel(_camera,"Area title","",0,256,17,Accent);
		_message=CameraLabel(_camera,"Delver notice","",0,-271,16,Paper);
		_stash=World.CreateEntity("Pack interface");_stash.SetParent(_camera,false);
		Rect("Pack panel",366,98,363,256,new(0.06f,0.09f,0.14f),108).Entity.SetParent(_stash,false);
		_inventory=Label("Pack contents","",366,118,15,Paper);_inventory.Entity.SetParent(_stash,false);
		_stash.SetEnabled(false);
		InitializeMap(0);
	}

	private void InitializeMap(int rank)
	{
		_depth=rank;_entered+=rank>0?1:0;_time=0;_bag=false;_stash.SetEnabled(false);
		Array.Clear(_room);
		_cell=6*W+5;_drawPosition=Iso(_cell);_step=0;
		if(rank==0)
		{
			Carve(2,2,19,14);_exit=6*W+8;_vital=Math.Max(_vital,15);
			_merchant.Transform.Position=Iso(6*W+3)+new Vector2(0,19);
		}
		else
		{
			_random=new(4601+rank*237+Mode*11);
			Carve(2,3,9,7);Carve(13,4,7,9);
			Carve(4,6,16,2);Carve(15,7,2,9);
			Carve(11,13,10,4);
			for(int i=0;i<9;i++)
			{
				int x=_random.Next(3,W-5),y=_random.Next(3,H-4);
				Carve(x,y,_random.Next(2,5),_random.Next(2,4));
				Carve(x,Math.Min(y,6),1,Math.Abs(y-6)+1);
			}
			_exit=15*W+18;
		}
		for(int i=0;i<_floor.Length;i++)
		{
			var color=rank==0?new Vector3(0.41f,0.32f,0.39f):new Vector3(0.47f,0.28f,0.37f);
			_floor[i].SetColor((_room[i]?color:Secondary*0.25f)*(0.66f+i%6*0.065f));
			_floor[i].Entity.SetVisible(_room[i]||i%3!=0);
		}
		_merchant.SetVisible(rank==0);_portal.Transform.Position=Iso(_exit)+new Vector2(0,36);
		_caption.Text=rank==0?"CINDER MARKET":$"VAULT DEPTH {rank} / 4";
		for(int i=0;i<_drops.Length;i++) { _drops[i].Ready=false;_drops[i].Sprite.Entity.SetVisible(false); }
		var cells=Enumerable.Range(0,_room.Length).Where(cell=>_room[cell]&&Distance(cell,_cell)>5).ToArray();
		for(int i=0;i<_horde.Length;i++)
		{
			var enemy=_horde[i];enemy.Life=rank>0&&i<9+rank*5?(i==0?10+rank*4:2+rank/2+Mode):0;
			enemy.Cell=i==0?(_exit-2):i==1?6*W+8:cells[_random.Next(cells.Length)];enemy.Hunt=0.3f+i%6*0.12f;
			enemy.Sprite.SetRegion(Vector2.Zero,Vector2.One,i==0?new(75,71):new(43));
			enemy.Sprite.SetColor(i==0?Accent:new(0.96f,0.47f+i%4*0.07f,0.60f));
			enemy.Sprite.Entity.SetVisible(enemy.Life>0);
		}
		if(rank>0) Drop(6*W+6,rank-1);
		Notice(rank==0?"E ENTER THE RUNE GATE":"DEFEAT THE VAULT KEEPER");
	}
	private void Carve(int x,int y,int width,int height)
	{
		for(int row=y;row<Math.Min(y+height,H-1);row++)
		for(int col=x;col<Math.Min(x+width,W-1);col++) _room[row*W+col]=true;
	}
	private static int Distance(int a,int b)=>Math.Abs(a%W-b%W)+Math.Abs(a/W-b/W);
	protected override void Simulate()
	{
		_time+=Step;_step-=Step;_attack-=Step;_swing-=Step;_invulnerable-=Step;_hint-=Step;
		if(Edge(258)) { _bag=!_bag;_stash.SetEnabled(_bag);DrawPack(); }
		if(_bag)
		{
			if(Edge(81)&&_pack.Count>0) { _selected=(_selected+1)%_pack.Count;DrawPack(); }
			if(Edge(257)&&_pack.Count>0)
			{
				int id=_pack[_selected];_equipped[_catalog[id].Slot]=id;_equip++;DrawPack();Notice(_catalog[id].Name.ToUpperInvariant()+" EQUIPPED");
			}
			return;
		}
		var direction=Drive();
		if(_step<=0&&direction!=Vector2.Zero)
		{
			int delta=Math.Abs(direction.X)>Math.Abs(direction.Y)?Math.Sign(direction.X):Math.Sign(direction.Y)*W;
			int next=_cell+delta;
			if((uint)next<_room.Length&&_room[next]) { _facing=Unit(Iso(next)-Iso(_cell));_cell=next; }
			_step=0.119f;
		}
		_drawPosition=Vector2.Lerp(_drawPosition,Iso(_cell),Step*13);
		_knight.Entity.Transform.Position=_drawPosition+new Vector2(0,27);_knight.FlipX=_facing.X<0;_knight.Order=Depth(_cell)+20;
		_camera.Transform.Position=Vector2.Lerp(_camera.Transform.Position,_drawPosition*0.67f,Step*8);
		if(Edge(69))
		{
			if(Distance(_cell,_exit)<=2)
			{
				if(_depth==0) InitializeMap(1);
				else if(_horde[0].Life<=0)
				{
					if(_depth==4) Finish("CINDER VAULT LIBERATED");
					else { Sound("Clear");InitializeMap(_depth+1); }
				}
				else Notice("KEEPER SEALS THE GATE");
			}
			else if(_depth==0&&Distance(_cell,6*W+3)<=2&&_metal>=12)
			{
				_metal-=12;_crystals++;_vital=18;_vendors++;Notice("MARKET TONIC ACQUIRED");Sound("Tap");
			}
		}
		if(Edge(88)&&_crystals>0&&_vital<18) { _crystals--;_vital=Math.Min(18,_vital+7);Notice("CINDER TONIC USED"); }
		if(Fire&&_attack<=0) Attack();
		_slash.SetVisible(_swing>0);
		for(int i=0;i<_horde.Length;i++)
		{
			var ember=_horde[i];if(ember.Life<=0)continue;
			int distance=Distance(ember.Cell,_cell);
			if((ember.Hunt-=Step)<=0&&distance is >1 and <10)
			{
				ember.Hunt=0.39f-i%5*0.029f;
				int next=_paths.NextStep(_room,ember.Cell,_cell);if(next>=0&&next!=_cell)ember.Cell=next;
			}
			ember.Sprite.Entity.Transform.Position=Iso(ember.Cell)+new Vector2(0,21+MathF.Sin(_time*2+i)*4);
			ember.Sprite.Order=Depth(ember.Cell)+19;
			if(distance<=1&&_invulnerable<=0)
			{
				int armor=_equipped[1]>=0?_catalog[_equipped[1]].Force:0;
				_vital-=Math.Max(1,2+(_depth+Mode)/2-armor/3);_invulnerable=0.86f;Sound("Miss");
				if(_vital<=0) { _vital=12;_metal=Math.Max(0,_metal-13);InitializeMap(0);Notice("DELVER RECOVERED AT MARKET");return; }
			}
		}
		foreach(var cache in _drops)
		{
			if(!cache.Ready||Distance(cache.Cell,_cell)>0)continue;
			cache.Ready=false;cache.Sprite.Entity.SetVisible(false);
			_pack.Add(cache.Item);_looted++;_metal+=3;
			Notice(_catalog[cache.Item].Name.ToUpperInvariant()+" PICKED UP");Sound("Start",0.37f);
		}
		if(_hint<=0)_message.Text="";
		Status(0,_depth==0?$"MARKET   LIFE {_vital:00}":$"VAULT {_depth}/4   LIFE {_vital:00}");
		Status(1,$"RANK {_ranks:00}   METAL {_metal:000}");
		Status(2,$"LOOT {_pack.Count:00}   TONIC {_crystals:00}");
	}
	private void Attack()
	{
		_attack=0.29f;_swing=0.12f;_swings++;
		_slash.Transform.State=new(){Position=_drawPosition+_facing*31+new Vector2(0,21),Rotation=MathF.Atan2(_facing.Y,_facing.X)*180/MathF.PI,Scale=Vector2.One};
		int power=_equipped[0]>=0?_catalog[_equipped[0]].Force:0;
		foreach(var enemy in _horde)
		{
			if(enemy.Life<=0||Distance(enemy.Cell,_cell)>1)continue;
			enemy.Life-=2+power+_ranks/3;_hits++;
			if(enemy.Life<=0)
			{
				_defeated++;_metal+=5;enemy.Sprite.Entity.SetVisible(false);
				if(_defeated%4==0)_ranks++;
				Drop(enemy.Cell,_random.Next(0,_catalog.Length));Sound("Break",0.36f);
			}
			else Sound("Hit",0.34f);
			return;
		}
		Sound("Tap",0.24f);
	}
	private void Drop(int cell,int id)
	{
		foreach(var cache in _drops)
		{
			if(cache.Ready)continue;
			cache.Ready=true;cache.Cell=cell;cache.Item=id;
			Paint(cache.Sprite,Iso(cell)+new Vector2(0,12),_catalog[id].Tier>=4?Accent:Secondary);return;
		}
	}
	private void DrawPack()
	{
		if(_pack.Count==0) { _inventory.Text="PACK EMPTY";return; }
		var relic=_catalog[_pack[_selected]];
		_inventory.Text=$"PACK {_selected+1}/{_pack.Count}\n\n{relic.Name.ToUpperInvariant()}\nPOWER +{relic.Force}\n\nQ NEXT  ENTER EQUIP";
	}
	private void Notice(string text){_hint=2.27f;_message.Text=text;}
	protected override object Snapshot()=>new { Depth=_depth,Entries=_entered,Swings=_swings,Hits=_hits,Loot=_looted,Equips=_equip,Merchants=_vendors,Defeated=_defeated,Rank=_ranks,Pack=_bag };
}
