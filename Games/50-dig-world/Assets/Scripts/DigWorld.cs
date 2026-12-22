using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Lion.Engine;

namespace LionArcade;

public sealed partial class DigWorld : TierFiveGame
{
	private const int Size=14, Tiles=Size*Size;
	private const float Pixel=34;
	private const int RenderColumns=40, RenderRows=24;
	private const byte Air=0, Earth=1, Slate=2, Ore=3, Timber=4, Masonry=5, Torch=6;
	private const int WorldWidth=4096;
	private static readonly Vector3[] TileColors=[Vector3.Zero,new(0.56f,0.38f,0.34f),new(0.43f,0.49f,0.62f),
		new(0.52f,0.91f,0.79f),new(0.71f,0.51f,0.34f),new(0.71f,0.65f,0.50f),new(1,0.75f,0.34f)];
	private sealed record Recipe(string Name,int Wood,int Stone,int Ore,int Result,int Count);
	private sealed record Edit(int X,int Y,byte Tile);
	private sealed record Saved(float X,float Y,int Health,int Wood,int Stone,int Ore,int Torches,int Bricks,int Pick,int Sigils,int Wins,Edit[] Edits);
	[JsonSerializable(typeof(Saved))]
	private sealed partial class QuarrySaveJson : JsonSerializerContext;
	private sealed class Chunk(ChunkCoordinate key)
	{
		public readonly ChunkCoordinate Key=key;
		public readonly byte[] Material=new byte[Tiles];
	}
	private struct TileView
	{
		public SpriteRenderer? Sprite;
		public int X,Y;
		public byte Material,Light;
	}
	private readonly Dictionary<(int X,int Y),byte> _edits=[];
	private readonly HashSet<(int X,int Y)> _lamps=[];
	private readonly Entity[] _motes=new Entity[8];
	private readonly Vector2[] _moteAt=new Vector2[8];
	private readonly int[] _moteHp=new int[8];
	private readonly TileView[] _tiles=new TileView[RenderColumns*RenderRows];
	private Recipe[] _recipes=[];
	private ChunkWindow<Chunk> _window=null!;
	private SpriteRenderer _dig=null!,_boss=null!,_pointer=null!;
	private TextRenderer _notice=null!,_recipe=null!,_resources=null!;
	private Entity _camera,_strikeArt,_chart;
	private Func<Vector2,bool> _blocked=null!;
	private Vector2 _place,_velocity,_bossAt;
	private int _health=9,_wood=5,_stone=6,_ore=3,_torches,_bricks=4,_pick=1,_sigils,_wins,_face=1,_recipeChoice;
	private int _loads,_released,_streams,_mined,_placed,_crafted,_lit,_saves,_restores,_hits,_bossLife,_jumps;
	private long _peakResident;
	private float _time,_hint,_lightBeat,_grace,_attack,_strike,_spawn;
	private bool _ground,_surfaceDirty=true,_craftOpen;
	private int _viewX=int.MinValue,_viewY=int.MinValue;

	protected override string Title=>"Dig World";
	protected override string Subtitle=>"THE AURORA QUARRY";
	protected override string Brief=>"MINE AND CRAFT / BUILD LIGHTED SHELTERS / CALL THE THREE BEACONS";
	protected override string Controls=>"A D MOVE   SPACE JUMP   X MINE   B BUILD   V LIGHT   TAB CRAFT   Z CUT";
	protected override string[] Modes=>["NEW QUARRY","CONTINUE QUARRY"];
	protected override Vector3 Accent=>new(0.98f,0.75f,0.49f);
	protected override Vector3 Secondary=>new(0.53f,0.92f,0.84f);
	private static int Cell(float value)=>(int)MathF.Floor(value/Pixel);
	private static Vector2 Center(int x,int y)=>new((x+0.5f)*Pixel,(y+0.5f)*Pixel);
	private static int Ground(int x)=>-4+(int)(MathF.Sin(x*0.152f)*2.2f+MathF.Sin(x*0.052f+2)*2.6f);
	private static bool Bounded(int x,int y)=>x>=-WorldWidth/2&&x<WorldWidth/2&&y is>=-192 and<192;
	private static bool Solid(byte tile)=>tile is >0 and <Torch;

	protected override void Build()
	{
		_recipes=JsonSerializer.Deserialize<Recipe[]>(Resources.ReadText("Data/Recipes.json"))??throw new InvalidDataException("Missing workshop recipes.");
		_camera=AttachInterfaceToCamera();ShadeHud(_camera);
		_blocked=p=>Solid(Read(Cell(p.X),Cell(p.Y)));
		_place=new(7.5f*Pixel,(Ground(7)+1)*Pixel+24);
		_dig=Piece("Aurora miner",1,_place,new(48,55),Paper,21);
		_boss=Piece("Beacon colossus",3,Vector2.Zero,new(140,122),new(1,0.63f,0.48f),18);_boss.Entity.SetVisible(false);
		_pointer=Piece("Edit target",0,Vector2.Zero,new(12),Secondary,15);
		_strikeArt=Rect("Quarry cut",0,0,60,5,Accent,24).Entity;
		for(int i=0;i<_motes.Length;i++)
		{
			_motes[i]=Piece("Lantern mite",3,Vector2.Zero,new(37),i%2==0?Secondary:Accent,16).Entity;
			_motes[i].SetVisible(false);
		}
		_resources=CameraLabel(_camera,"Material stock","",0,260,16,Secondary);
		_notice=CameraLabel(_camera,"Field notice","",0,-271,15,Accent);
		_chart=World.CreateEntity("Workshop");_chart.SetParent(_camera,false);
		Rect("Recipe console",345,113,401,259,new(0.06f,0.125f,0.16f),82).Entity.SetParent(_chart,false);
		_recipe=Label("Recipe list","",345,115,15,Paper);_recipe.Entity.SetParent(_chart,false);
		_chart.SetEnabled(false);
		if(Mode==1&&LoadSaved() is {Edits.Length:<=250000} save&&float.IsFinite(save.X)&&float.IsFinite(save.Y)&&Bounded(Cell(save.X),Cell(save.Y)))
		{
			foreach(var edit in save.Edits)
			{
				if(!Bounded(edit.X,edit.Y)||edit.Tile>Torch)continue;
				var cell=(edit.X,edit.Y);
				_edits[cell]=edit.Tile;
				if(edit.Tile==Torch)_lamps.Add(cell);else _lamps.Remove(cell);
			}
			_place=new(save.X,save.Y);_health=Math.Clamp(save.Health,1,9);_wood=Math.Clamp(save.Wood,0,9999);_stone=Math.Clamp(save.Stone,0,9999);
			_ore=Math.Clamp(save.Ore,0,9999);_torches=Math.Clamp(save.Torches,0,9999);_bricks=Math.Clamp(save.Bricks,0,9999);
			_pick=Math.Clamp(save.Pick,1,4);_sigils=Math.Clamp(save.Sigils,0,9999);_wins=Math.Clamp(save.Wins,0,3);_restores++;
		}
		_window=new(LoadChunk,ReleaseChunk);
		_camera.Transform.Position=_place+new Vector2(80,68);
		MoveWindow();
		for(int i=0;i<4;i++) Respawn(i,_place.X+268+i*108);
		Notice("C CRAFT  F SAVE  E CALL A BEACON");
	}

	private static byte Original(int x,int y)
	{
		if(!Bounded(x,y))return Slate;
		int top=Ground(x);
		if(y>top)
			return (x==11||Math.Abs(x)%17==10)&&y<=top+3?Timber:Air;
		int depth=top-y;
		uint salt=unchecked((uint)x*2971215073u ^ (uint)y*1428571u);
		salt^=salt>>16;salt*=2246822519u;
		if(depth>3 && MathF.Sin(x*0.23f+y*0.10f)+MathF.Sin(y*0.41f+x*0.11f)>1.21f)return Air;
		if(depth>1 && salt%27u is 0 or 1 or 2)return Ore;
		return depth<4?Earth:Slate;
	}
	private byte Read(int x,int y)
	{
		if(_edits.TryGetValue((x,y),out byte change))return change;
		return Original(x,y);
	}
	private Chunk LoadChunk(ChunkCoordinate key)
	{
		var chunk=new Chunk(key);
		for(int i=0;i<Tiles;i++)
		{
			int x=key.X*Size+i%Size,y=key.Y*Size+i/Size;
			chunk.Material[i]=Read(x,y);
		}
		_loads++;
		return chunk;
	}
	private void ReleaseChunk(Chunk chunk)=>_released++;
	private void MoveWindow()
	{
		var key=ChunkCoordinate.FromCell(Cell(_place.X),Cell(_place.Y),Size);
		if(_window.Move(key,1)){_streams++;_surfaceDirty=true;}
	}
	private byte LightLevel(int x,int y)
	{
		int shade=y>=Ground(x)-1 ? 6 : Math.Max(1,5-(Ground(x)-y)/3);
		int px=Cell(_place.X),py=Cell(_place.Y);
		int near=Math.Abs(x-px)+Math.Abs(y-py);
		if(near<5)shade=Math.Max(shade,6-near/2);
		foreach(var lamp in _lamps)
		{
			int range=Math.Abs(x-lamp.X)+Math.Abs(y-lamp.Y);
			if(range<=5)shade=Math.Max(shade,6-range/2);
		}
		return (byte)shade;
	}
	private byte VisibleMaterial(int x,int y)
	{
		var chunk=_window.Find(ChunkCoordinate.FromCell(x,y,Size));
		if(chunk is null)return Read(x,y);
		return chunk.Material[(y-chunk.Key.Y*Size)*Size+x-chunk.Key.X*Size];
	}
	private void DrawTiles(Vector2 camera)
	{
		int left=Cell(camera.X)-RenderColumns/2,bottom=Cell(camera.Y)-RenderRows/2;
		_lightBeat-=Step;
		if(!_surfaceDirty&&_lightBeat>0&&left==_viewX&&bottom==_viewY)return;
		_viewX=left;_viewY=bottom;_surfaceDirty=false;_lightBeat=0.16f;
		// Keep a tile's slot stable as the viewport moves. Entering cells reuse slots from the opposite edge.
		for(int y=bottom;y<bottom+RenderRows;y++)
		for(int x=left;x<left+RenderColumns;x++)
		{
			int col=(x%RenderColumns+RenderColumns)%RenderColumns,row=(y%RenderRows+RenderRows)%RenderRows;
			byte material=VisibleMaterial(x,y);
			DrawTile(ref _tiles[row*RenderColumns+col],x,y,material,material==Air?(byte)0:LightLevel(x,y));
		}
	}
	private void DrawTile(ref TileView view,int x,int y,byte kind,byte light)
	{
		var art=view.Sprite;
		byte previous=view.Material;
		if(kind==Air)
		{
			if(previous!=Air)art!.Entity.SetVisible(false);
			view.Material=Air;
			return;
		}
		bool torch=kind==Torch;
		Vector2 size=torch?new(16,24):new(Pixel);
		if(art is null)
		{
			art=Piece("Quarry tile",torch?0:2,Center(x,y),size,TileColors[kind],torch?11:5);
			view.Sprite=art;
		}
		else
		{
			if(previous==Air||view.X!=x||view.Y!=y)art.Entity.Transform.Position=Center(x,y);
			if(previous==Air)art.Entity.SetVisible(true);
			if(previous==Air||torch!=(previous==Torch))
			{
				art.Texture=TextureAsset.FromPath(torch?"Art/Piece0.png":"Art/Piece2.png");
				art.SetRegion(Vector2.Zero,Vector2.One,size);
				art.Order=torch?11:5;
			}
		}
		if(kind!=previous||light!=view.Light)art.SetColor(TileColors[kind]*(torch?1:(0.23f+light*0.12f)));
		view.X=x;view.Y=y;view.Material=kind;view.Light=light;
	}
	private bool Put(int x,int y,byte tile)
	{
		if(!Bounded(x,y)||Read(x,y)==tile)return false;
		if(tile==Original(x,y))_edits.Remove((x,y));else _edits[(x,y)]=tile;
		if(tile==Torch)_lamps.Add((x,y));else _lamps.Remove((x,y));
		var chunk=_window.Find(ChunkCoordinate.FromCell(x,y,Size));
		if(chunk is not null)
		{
			int index=(y-chunk.Key.Y*Size)*Size+x-chunk.Key.X*Size;
			chunk.Material[index]=tile;
		}
		_surfaceDirty=true;
		return true;
	}

	protected override void Simulate()
	{
		_time+=Step;_hint-=Step;_grace-=Step;_attack-=Step;_strike-=Step;_spawn-=Step;
		float drive=Drive().X;
		if(drive!=0)_face=Math.Sign(drive);
		_velocity.X=MoveTowards(_velocity.X,drive*315,1535*Step);
		if(Edge(32)&&_ground){_velocity.Y=548;_jumps++;Sound("Tap",0.26f);}
		_velocity.Y=Math.Max(-911,_velocity.Y-1128*Step);
		_place=MoveGrid(_place,ref _velocity,Step,new(13,20),_blocked,out _ground);
		MoveWindow();
		_camera.Transform.Position=Vector2.Lerp(_camera.Transform.Position,_place+new Vector2(91,70),Step*7);
		_dig.Entity.Transform.Position=_place;_dig.FlipX=_face<0;
		if(Edge(258)){_craftOpen=!_craftOpen;_chart.SetEnabled(_craftOpen);DrawRecipe();}
		if(Edge(82)){_recipeChoice=(_recipeChoice+1)%_recipes.Length;DrawRecipe();}
		if(Edge(67))Craft();
		if(Edge(88))MineNear();
		if(MouseEdge(0))Mine(Cell((Input.PointerPosition+_camera.Transform.Position).X),Cell((Input.PointerPosition+_camera.Transform.Position).Y));
		if(Edge(66))Place(false);
		if(Edge(86))Place(true);
		if(MouseEdge(1))Place(false,true);
		_pointer.Entity.Transform.Position=Center(Cell(_place.X)+_face,Cell(_place.Y)-1);
		if(Edge(70))Persist();
		if(Edge(69))
		{
			if(_bossLife==0&&_sigils>0&&_wins<3)
			{
				_sigils--;_bossLife=12+_wins*7;_bossAt=_place+new Vector2(226,113);
				_boss.Entity.SetVisible(true);Notice("AURORA BEACON WAKES");Sound("Start");
			}
			else Notice("CRAFT A BEACON SEAL TO CALL THE COLOSSUS");
		}
		if(Edge(90)&&_attack<=0)
		{
			_attack=0.26f;_strike=0.18f;
			Vector2 blade=_place+new Vector2(_face*39,4);
			for(int i=0;i<_motes.Length;i++)
			{
				if(_moteHp[i]<=0||!Near(_moteAt[i],blade,42))continue;
				_moteHp[i]-=_pick;_hits++;if(_moteHp[i]<=0){_ore++;_motes[i].SetVisible(false);Sound("Break",0.36f);}
			}
			if(_bossLife>0&&Near(blade,_bossAt,79))
			{
				_bossLife-=_pick;_hits++;
				if(_bossLife<=0){_bossLife=0;_wins++;_boss.Entity.SetVisible(false);_ore+=8;Notice("COLOSSUS QUIET");Sound("Clear");if(_wins>=3){Persist();Finish("AURORA QUARRY RESTORED");}}
			}
			Sound("Tap",0.24f);
		}
		_strikeArt.SetVisible(_strike>0);_strikeArt.Transform.Position=_place+new Vector2(_face*31,6);
		AdvanceCreatures();
		DrawTiles(_camera.Transform.Position);
		if(_hint<=0)_notice.Text="";
		_resources.Text=$"WOOD {_wood:00}   STONE {_stone:00}   ORE {_ore:00}   TORCH {_torches:00}   BLOCK {_bricks:00}";
		Status(0,$"HEART {_health}/9   PICK {_pick}");
		Status(1,$"X {Cell(_place.X):+0000;-0000;0000}   DEPTH {Math.Max(0,-Cell(_place.Y)):000}");
		Status(2,_bossLife>0?$"COLOSSUS {_bossLife:00}":$"BEACONS {_wins}/3");
	}

	private void MineNear()
	{
		int x=Cell(_place.X),y=Cell(_place.Y);
		if(!Mine(x+_face,y)&&!Mine(x+_face,y-1))Mine(x,y-1);
	}
	private bool Mine(int x,int y)
	{
		byte at=Read(x,y);
		if(at==Air||!Near(Center(x,y),_place,Pixel*5.1f)||!Put(x,y,Air))return false;
		if(at==Timber)_wood+=2;else if(at==Ore)_ore++;else if(at==Torch)_torches++;else _stone++;
		_mined++;Sound("Break",0.31f);return true;
	}
	private void Place(bool torch,bool aimed=false)
	{
		Vector2 target=aimed?Input.PointerPosition+_camera.Transform.Position:_place+new Vector2(_face*43,torch?5:-20);
		int x=Cell(target.X),y=Cell(target.Y);
		if(!Near(Center(x,y),_place,Pixel*5.1f)||Read(x,y)!=Air||!torch&&Near(Center(x,y),_place,25))return;
		if(torch&&_torches>0&&Put(x,y,Torch)){_torches--;_lit++;Notice("TORCH LIGHTS THE QUARRY");Sound("Tap");}
		if(!torch&&_bricks>0&&Put(x,y,Masonry)){_bricks--;_placed++;Sound("Tap");}
	}
	private void Craft()
	{
		var recipe=_recipes[_recipeChoice];
		if(_wood<recipe.Wood||_stone<recipe.Stone||_ore<recipe.Ore){Notice("MATERIALS MISSING");return;}
		if(recipe.Result==2&&_pick>=4){Notice("PICK FULLY UPGRADED");return;}
		_wood-=recipe.Wood;_stone-=recipe.Stone;_ore-=recipe.Ore;
		switch(recipe.Result){case 0:_torches+=recipe.Count;break;case 1:_bricks+=recipe.Count;break;case 2:_pick+=recipe.Count;break;case 3:_sigils+=recipe.Count;break;}
		_crafted++;DrawRecipe();Notice(recipe.Name.ToUpperInvariant()+" CRAFTED");Sound("Clear");
	}
	private void DrawRecipe()
	{
		var selected=_recipes[_recipeChoice];
		_recipe.Text=$"QUARRY WORKSHOP\n\n{_recipeChoice+1}/{_recipes.Length}  {selected.Name.ToUpperInvariant()}\n\nW {selected.Wood}   ST {selected.Stone}   ORE {selected.Ore}\n\nR NEXT  C CRAFT";
	}
	private void Respawn(int index,float x)
	{
		_moteAt[index]=new(x,(Ground(Cell(x))+1)*Pixel+24);
		_moteHp[index]=2+_wins;_motes[index].SetVisible(true);
	}
	private void AdvanceCreatures()
	{
		for(int i=0;i<_motes.Length;i++)
		{
			if(_moteHp[i]<=0)continue;
			Vector2 at=_moteAt[i];float distance=MathF.Abs(at.X-_place.X);
			if(distance<298)at.X+=Math.Sign(_place.X-at.X)*(72+i*5)*Step;
			at.Y=(Ground(Cell(at.X))+1)*Pixel+26+MathF.Sin(_time*4+i)*12;
			_moteAt[i]=at;_motes[i].Transform.Position=at;
			if(Near(at,_place,28))Hurt();
		}
		if(_spawn<=0)
		{
			_spawn=4.8f;
			for(int i=0;i<_motes.Length;i++)
			{
				if(_moteHp[i]>0&&Math.Abs(_moteAt[i].X-_place.X)<1620)continue;
				Respawn(i,_place.X+440+i*73);break;
			}
		}
		if(_bossLife>0)
		{
			Vector2 target=_place+new Vector2(MathF.Sin(_time*2.05f)*112,63+MathF.Cos(_time*2.22f)*59);
			_bossAt=Vector2.Lerp(_bossAt,target,Step*(1.9f+_wins*0.35f));_boss.Entity.Transform.Position=_bossAt;
			if(Near(_bossAt,_place,48))Hurt();
		}
	}
	private void Hurt()
	{
		if(_grace>0)return;
		_grace=1.08f;_health--;Sound("Miss");
		if(_health<=0)Finish("QUARRY SIGNAL LOST");
	}
	private void Persist()
	{
		var patches=new Edit[_edits.Count];
		int index=0;
		foreach(var (cell,tile) in _edits)patches[index++]=new Edit(cell.X,cell.Y,tile);
		var save=new Saved(_place.X,_place.Y,_health,_wood,_stone,_ore,_torches,_bricks,_pick,_sigils,_wins,patches);
		if(SaveProfile("DigWorld","quarry.json",JsonSerializer.SerializeToElement(save,QuarrySaveJson.Default.Saved)))
		{_saves++;Notice("QUARRY SAVED");}
		else Notice("SAVE FAILED");
	}
	private static Saved? LoadSaved()
	{
		using var document=LoadProfile<JsonDocument>("DigWorld","quarry.json");
		try { return document?.RootElement.Deserialize(QuarrySaveJson.Default.Saved); }
		catch(JsonException) { return null; }
	}
	private void Notice(string text){_hint=2.25f;_notice.Text=text;}
	protected override object Snapshot()
	{
		_peakResident=Math.Max(_peakResident,Environment.WorkingSet);
		return new { X=Cell(_place.X),Y=Cell(_place.Y),Loaded=_window.Count,Loads=_loads,Released=_released,Streams=_streams,Workshop=_craftOpen,
			Mined=_mined,Crafted=_crafted,Placed=_placed,Torches=_lit,Edits=_edits.Count,Save=_saves,Restored=_restores,Boss=_bossLife,Jumps=_jumps,
			ResidentMiB=Math.Round(_peakResident/1048576.0,1) };
	}
}
