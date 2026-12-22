using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class NightCastle : TierFiveGame
{
	private const int Rooms=20;
	private static readonly string[] Titles=["SABLE GATE","LANTERN QUAY","GLASS STAIR","FALLEN REFECTORY","BELL LIFT",
		"CRIMSON WALK","OSSUARY","MOTH VAULT","GILDED LOFT","QUARTZ CELLAR",
		"THORN ARCH","CISTERN","ORGAN HALL","SHADOW TOWER","GHOST LIBRARY",
		"CARILLON","TIDE KEEP","IVORY BRIDGE","MOON ARMORY","NIGHT THRONE"];
	private static readonly string[] Relics=["LINEN CLOAK","CINDER EDGE","LEAP SEAL","TIDE LANTERN","CROWN EDGE","ECHO RING"];
	private static readonly int[] Sources=[0,1,2,7,15,17];
	private sealed record Save(int Room,int Inventory,int Equipped,int Visited,int Cleared,int Power,int XP,int Health);
	private sealed record Travel(int Mode,Save State,int Entry,int Streams,int Swings,int Loot,int Equipped,int Kills,int Saves);
	private static readonly SceneHandoff<Travel> Stream=new();
	private readonly List<Ledge> _ledges=[];
	private readonly Entity[] _foes=new Entity[7],_markers=new Entity[4];
	private readonly Vector2[] _foeAt=new Vector2[7];
	private readonly int[] _health=new int[7];
	private readonly SpriteRenderer[] _chart=new SpriteRenderer[Rooms],_gear=new SpriteRenderer[6];
	private SpriteRenderer _champion=null!,_treasure=null!;
	private SpriteAnimator _animator=null!;
	private readonly SpriteAnimationClip _idle=new(8,1,0,1,1,new(59,67));
	private readonly SpriteAnimationClip _walk=new(8,1,1,4,0.094f,new(59,67));
	private readonly SpriteAnimationClip _cut=new(8,1,5,3,0.095f,new(59,67),false);
	private Entity _camera,_packPanel,_mapPanel,_blade,_shrine;
	private Packet[] _wisps=[];
	private TextRenderer _title=null!,_notice=null!,_packText=null!;
	private Vector2 _foot,_speed,_arrival,_lootPoint;
	private int _room,_inventory,_equipped=-1,_visited,_cleared,_power,_xp,_life=11,_entry,_streamed,_swings,_loot,_equips,_kills,_saves,_restored,_selection,_face=1;
	private float _strike,_grace,_delay,_time,_hint,_fire;
	private bool _ground,_secondJump,_map,_pack,_hit,_leaving;

	protected override string Title=>"Night Castle";
	protected override string Subtitle=>"THE SABLE CARILLON";
	protected override string Brief=>"EXPLORE 20 ROOMS / FIND RELICS / REACH THE NIGHT THRONE";
	protected override string Controls=>"A D MOVE   SPACE JUMP   X EDGE   C LANTERN   TAB MAP   I PACK   F SAVE";
	protected override string[] Modes=>["NEW VIGIL","CONTINUE VIGIL"];
	protected override Vector3 Accent=>new(0.97f,0.75f,0.48f);
	protected override Vector3 Secondary=>new(0.62f,0.67f,0.91f);
	protected override int? ContinueMode
	{
		get
		{
			var transfer=Stream.Receive();
			if(transfer is null) return null;
			Restore(transfer.State);_entry=transfer.Entry;_streamed=transfer.Streams;_swings=transfer.Swings;_loot=transfer.Loot;
			_equips=transfer.Equipped;_kills=transfer.Kills;_saves=transfer.Saves;return transfer.Mode;
		}
	}
	private int Rank=>1+_xp/24;
	private int Maximum=>10+Math.Min(6,Rank);
	private bool Shrine=>_room%5==0;
	private int Relic=>Array.IndexOf(Sources,_room);
	private Save State()=>new(_room,_inventory,_equipped,_visited,_cleared,_power,_xp,_life);
	private void Restore(Save state)
	{
		_room=state.Room;_inventory=state.Inventory&63;_equipped=state.Equipped is >=0 and <6&&(_inventory&(1<<state.Equipped))!=0?state.Equipped:-1;
		_visited=state.Visited&0xFFFFF;_cleared=state.Cleared&0xFFFFF;_power=state.Power&7;_xp=Math.Clamp(state.XP,0,4800);_life=Math.Clamp(state.Health,1,Maximum);
	}

	protected override void Build()
	{
		if(Mode==1&&_streamed==0&&LoadProfile<Save>("NightCastle","vigil.json") is {Room:>=0 and <Rooms} saved)
		{ Restore(saved);_restored++; }
		_camera=AttachInterfaceToCamera();ShadeHud(_camera);
		Rect("Castle room",0,0,1140,502,new(0.107f,0.091f,0.16f),0);
		for(int i=0;i<13;i++)
		{
			float x=-536+i*89;
			Rect("Belfry buttress",x,5,19,483,Secondary*0.24f,1);
			Rect("Belfry capital",x,186,55,8,Secondary*0.33f,2);
			if(i%2==0)Piece("Oil lamp",0,new(x+23,152),new(17,24),Accent*0.68f,3);
		}
		_ledges.AddRange([new(-566,566,-199),new(-487,-248,-78+_room%3*11),
			new(-157,155,46+_room%2*9),new(246,529,-76+_room%4*9),new(-178,184,180)]);
		if(_room%3==2)_ledges.Add(new(274,490,116));
		foreach(var ledge in _ledges)
		{
			float width=ledge.Right-ledge.Left;
			float x=(ledge.Left+ledge.Right)*0.5f;
			Piece("Sable stone",2,new(x,ledge.Top-13),new(width,26),Secondary*(0.42f+_room%4*0.055f),6);
			Rect("Sable line",x,ledge.Top,width,3,Accent*0.43f,7);
		}
		Vector2[] exit=[new(550,-145),new(-550,-145),new(0,230),new(0,-219)];
		for(int i=0;i<_markers.Length;i++)
			_markers[i]=Piece("Castle portal",2,exit[i],i<2?new(38,96):new(105,25),Accent,9).Entity;
		_champion=Sprite("Sable knight","Art/CastleAtlas.png",Vector2.Zero,new(59,67),23,Paper);
		_animator=new(_champion);_animator.Play(_idle);
		_blade=Rect("Chain edge",0,0,78,5,Accent,24).Entity;
		_shrine=Piece("Vigil shrine",2,new(-99,-169),new(45,59),Secondary,11).Entity;_shrine.SetVisible(Shrine);
		_lootPoint=new(_room%5==0?-252:-206,-168);
		_treasure=Piece("Castle gear",0,_lootPoint,new(32),Accent,13);
		_wisps=BuildPackets(29,19);
		for(int i=0;i<_foes.Length;i++)
		{
			_foeAt[i]=i==0?new(-105,-168):new(45+i%4*109,i%2==0?-164:84);
			if(_room==19&&i==6)_foeAt[i]=new(329,-139);
			bool alive=(_cleared&(1<<_room))==0&&i<(_room==19?7:2+_room%4);
			_health[i]=alive?2+_room/7+(i==6?19:0):0;
			_foes[i]=Piece("Sable shade",3,_foeAt[i],i==6?new(119,113):new(43,49),i%2==0?Accent:Secondary,15).Entity;
			_foes[i].SetVisible(alive);
		}
		_title=CameraLabel(_camera,"Room title",Titles[_room],0,262,17,Accent);
		_notice=CameraLabel(_camera,"Castle notice","",0,-270,15,Paper);
		_mapPanel=World.CreateEntity("Castle chart");_mapPanel.SetParent(_camera,false);
		Rect("Chart glass",337,135,415,178,new(0.07f,0.08f,0.15f),69).Entity.SetParent(_mapPanel,false);
		for(int i=0;i<Rooms;i++)
		{
			_chart[i]=Rect("Castle room on map",168+i%5*83,74+i/5*38,70,24,Secondary,71);
			_chart[i].Entity.SetParent(_mapPanel,false);
		}
		_mapPanel.SetEnabled(false);
		_packPanel=World.CreateEntity("Relic cabinet");_packPanel.SetParent(_camera,false);
		Rect("Inventory glass",0,8,615,283,new(0.071f,0.083f,0.14f),77).Entity.SetParent(_packPanel,false);
		for(int i=0;i<_gear.Length;i++)
		{
			_gear[i]=Piece("Relic slot",0,new(-247+i*99,43),new(36),Accent,79);
			_gear[i].Entity.SetParent(_packPanel,false);
		}
		_packText=Label("Relic details","",0,-35,17,Paper);_packText.Entity.SetParent(_packPanel,false);
		_packPanel.SetEnabled(false);
		_foot=_entry switch {1=>new(-502,-199),2=>new(502,-199),3=>new(0,-197),4=>new(0,181),_=>new(-392,-199)};
		_arrival=_entry switch {1=>new(-218,0),2=>new(218,0),3=>new(0,-132),4=>new(0,132),_=>Vector2.Zero};
		_visited|=1<<_room;_delay=0.55f;_grace=0.92f;_ground=true;
		Notice(Shrine?"F SAVE AT THE VIGIL SHRINE":"THE CARILLON ECHOES");
	}

	private int ExitRoom(int gate)=>gate switch {0=>_room%5<4?_room+1:-1,1=>_room%5>0?_room-1:-1,2=>_room<15?_room+5:-1,_=>_room>=5?_room-5:-1};
	private bool Locked(int room)=>room switch {4 or 9=>(_power&1)==0,8 or 13=>(_power&2)==0,19=>_power!=7,_=>false};
	protected override void Simulate()
	{
		if(_leaving)return;
		_delay-=Step;_hint-=Step;_time+=Step;_grace-=Step;_strike-=Step;_fire-=Step;
		if(Edge(73))
		{
			_pack=!_pack;_packPanel.SetEnabled(_pack);
			if(_pack) DrawPack();
		}
		if(_pack)
		{
			if(Edge(263)||Edge(65))_selection=(_selection+5)%6;
			if(Edge(262)||Edge(68))_selection=(_selection+1)%6;
			if(Edge(257)&&(_inventory&(1<<_selection))!=0) { _equipped=_selection;_equips++;Sound("Start"); }
			DrawPack();return;
		}
		if(Edge(258)) {_map=!_map;_mapPanel.SetEnabled(_map);}
		if(_map)for(int i=0;i<_chart.Length;i++)_chart[i].SetColor(i==_room?Accent:(_visited&(1<<i))!=0?Secondary*0.83f:Secondary*0.21f);
		_arrival=Vector2.Lerp(_arrival,Vector2.Zero,Step*9);_camera.Transform.Position=_arrival;
		Vector2 drive=Drive();
		if(drive.X!=0)_face=Math.Sign(drive.X);
		_speed.X=MoveTowards(_speed.X,drive.X*278,1426*Step);
		if(Edge(32)&&(_ground||_secondJump))
		{
			if(!_ground)_secondJump=false;
			_speed.Y=536;_ground=false;Sound("Tap",0.25f);
		}
		Vector2 previous=_foot;
		_speed.Y-=1074*Step;_foot+=_speed*Step;_ground=false;
		foreach(var ledge in _ledges)
		{
			if(!ledge.Land(previous,_foot,out var point))continue;
			_foot.Y=point.Y;_speed.Y=0;_ground=true;_secondJump=(_power&1)!=0;
		}
		int gate=_foot.X>537?0:_foot.X<-537?1:MathF.Abs(_foot.X)<62&&drive.Y>0&&_foot.Y>165?2:MathF.Abs(_foot.X)<64&&drive.Y<0&&_foot.Y<-171?3:-1;
		if(gate>=0&&_delay<=0)
		{
			int room=ExitRoom(gate);
			if(room>=0&&!Locked(room))
			{
				string path=room==0?"Scenes/Arcade.lnscene":$"Scenes/Room{room+1:000}.lnscene";
				_leaving=Stream.Transfer(World,path,new(Mode,State() with {Room=room},gate+1,_streamed+1,_swings,_loot,_equips,_kills,_saves));
				if(_leaving)return;
			}
			if(room>=0) Notice("VIGIL RELIC REQUIRED");
			_delay=0.29f;
		}
		_foot=Vector2.Clamp(_foot,new(-549,-199),new(549,239));
		Vector2 body=_foot+new Vector2(0,28);
		if(Edge(88)&&_strike<=0)
		{
			_strike=0.33f;_hit=false;_swings++;_animator.Play(_cut,true);Sound("Tap",0.38f);
		}
		else if(_strike<=0)_animator.Play(drive.X!=0?_walk:_idle);
		_animator.Update(Step);_champion.FlipX=_face<0;_champion.Entity.Transform.Position=body;
		bool active=_strike>0&&_animator.Frame is 1 or 2;
		_blade.SetVisible(active);_blade.Transform.Position=body+new Vector2(_face*54,7);
		if(Key(67)&&(_power&2)!=0&&_fire<=0)
		{
			_fire=0.47f;Launch(_wisps,body,new(_face*573,0),1.7f,0,2,Secondary);Sound("Tap",0.33f);
		}
		bool hasLoot=Relic>=0&&(_inventory&(1<<Relic))==0;
		_treasure.Entity.SetVisible(hasLoot);
		if(hasLoot&&Near(body,_lootPoint,38))
		{
			_inventory|=1<<Relic;_loot++;_selection=Relic;
			if(Relic==2)_power|=1;if(Relic==3)_power|=2;if(Relic==4)_power|=4;
			Notice(Relics[Relic]+" FOUND");Sound("Clear");
		}
		ForwardCombat(body,active);
		if(Edge(70))
		{
			if(Shrine)
			{
				_life=Maximum;
				if(SaveProfile("NightCastle","vigil.json",State())) {_saves++;Notice("VIGIL SAVED");}
				else Notice("SAVE FAILED");
			}
			else Notice("FIND A VIGIL SHRINE");
		}
		for(int i=0;i<_markers.Length;i++)
		{
			int room=ExitRoom(i);_markers[i].SetVisible(room>=0);
			_markers[i].GetComponent<SpriteRenderer>()!.SetColor(Locked(room)?Secondary*0.54f:Accent*0.72f);
		}
		if(_hint<=0)_notice.Text="";
		Status(0,$"LVL {Rank:00}   LIFE {_life:00}");
		Status(1,$"CASTLE {_room+1:00}/20");
		Status(2,_equipped>=0?Relics[_equipped]:$"RELICS {BitOperations.PopCount((uint)_inventory):00}");
	}
	private void ForwardCombat(Vector2 body,bool active)
	{
		for(int i=0;i<_foes.Length;i++)
		{
			if(_health[i]<=0)continue;
			Vector2 at=_foeAt[i]+new Vector2(MathF.Sin(_time*1.7f+i)*43,MathF.Sin(_time*1.1f+i)*8);
			_foes[i].Transform.Position=at;
			if(active&&!_hit&&Math.Abs(at.Y-body.Y)<52&&(at.X-body.X)*_face is >=-17 and <115)
			{
				_hit=true;Damage(i,2+Rank/3+(_equipped is 1 or 4?2:0));
			}
			if(_health[i]>0&&_grace<=0&&Near(body,at,i==6?53:30))
			{
				_grace=1.15f;_life-=(_equipped==0?1:2);Sound("Miss");
				if(_life<=0){Finish("THE VIGIL ENDED");return;}
			}
			if(i==6&&(int)(_time*60)%65==2)
				for(int j=-1;j<=1;j++)Launch(_wisps,at,new(-351,j*104),2.4f,1,1,Accent);
		}
		foreach(var bolt in _wisps)
		{
			if(bolt.Life<=0)continue;
			Move(bolt);
			if(bolt.Side==1)
			{
				if(_grace<=0&&SweptNear(bolt.Previous,bolt.Position,body,23))
				{Stop(bolt);_grace=0.95f;_life--;Sound("Miss");if(_life<=0)Finish("THE VIGIL ENDED");}
				continue;
			}
			for(int i=0;i<_foes.Length;i++)
			{
				if(_health[i]<=0||!SweptNear(bolt.Previous,bolt.Position,_foes[i].Transform.Position,i==6?50:26))continue;
				Damage(i,bolt.Power);Stop(bolt);break;
			}
		}
		if(_health.All(hp=>hp<=0))
		{
			_cleared|=1<<_room;
			if(_room==19)Finish("SABLE CARILLON SILENCED");
		}
	}
	private void Damage(int index,int damage)
	{
		_health[index]-=damage;Sound("Hit",0.35f);
		if(_health[index]<=0){_foes[index].SetVisible(false);_xp+=8+_room/4;_kills++;}
	}
	private void DrawPack()
	{
		for(int i=0;i<_gear.Length;i++)_gear[i].SetColor((_inventory&(1<<i))==0?Dim*0.28f:i==_selection?Accent:Secondary);
		_packText.Text=$"{Relics[_selection]}\n\n{((_inventory&(1<<_selection))==0?"UNFOUND":_equipped==_selection?"EQUIPPED":"ENTER EQUIP")}\nARROWS SELECT  I CLOSE";
	}
	private void Notice(string text){_hint=2.19f;_notice.Text=text;}
	protected override object Snapshot()=>new { Room=_room,Streams=_streamed,Relics=BitOperations.PopCount((uint)_inventory),Loot=_loot,Equips=_equips,Swings=_swings,Kills=_kills,Level=Rank,XP=_xp,Saves=_saves,Restored=_restored,Map=_map,Pack=_pack };
}
