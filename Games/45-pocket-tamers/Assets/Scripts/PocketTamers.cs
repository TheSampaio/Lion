using System.Numerics;
using System.Text.Json;
using Lion.Engine;

namespace LionArcade;

public sealed class PocketTamers : TierFiveGame
{
	private sealed record Species(int Id,string Name,string Element,int Vitality,int Attack,int WildZone);
	private sealed record Journal(int Zone,int Lead,int[] Captured,int Stars,int Encounters);
	private sealed record Exchange(int Version,int Id);
	private sealed class Wild(SpriteRenderer art,Vector2 at)
	{
		public readonly SpriteRenderer Art=art;
		public readonly Vector2 At=at;
		public int Id;
		public bool Available;
	}
	private static readonly string[] Habitats=["REEDBANK","LANTERN SHORE","MOSS TERRACE","TIDE GROVE","QUARTZ DUNES","THE LOTUS FEN"];
	private static readonly string[] Commands=["PULSE","REST","TAME","FLEE"];
	private readonly List<int> _team=[];
	private readonly Wild[] _wild=new Wild[6];
	private readonly SpriteRenderer[] _land=new SpriteRenderer[22],_dex=new SpriteRenderer[32];
	private readonly Entity[] _offered=new Entity[4];
	private Species[] _catalog=[];
	private SpriteRenderer _walker=null!,_friend=null!,_rival=null!,_friendBar=null!,_rivalBar=null!;
	private TextRenderer _caption=null!,_message=null!,_leadName=null!,_wildName=null!;
	private Entity _gate,_battlePanel,_journalPanel;
	private int _zone,_lead,_seen,_tamed,_surveys,_spells,_encounters,_wins,_restores,_saves,_exports,_imports,_round,_wildIndex=-1;
	private int _ownLife,_wildLife,_stars;
	private Vector2 _place;
	private float _hint,_wind,_delay;
	private bool _battle,_journal;
	private readonly Random _random=new(4531);

	protected override string Title=>"Pocket Tamers";
	protected override string Subtitle=>"REEDBANK FIELD GUIDE";
	protected override string Brief=>"MEET 32 MARSH SPECIES / TAME COMPANIONS / FILL THE GUIDE";
	protected override string Controls=>"WASD WALK   Q LEAD   TAB GUIDE   F SAVE   X / I EXCHANGE";
	protected override string[] Modes=>["NEW FIELD GUIDE","CONTINUE FIELD GUIDE"];
	protected override Vector3 Accent=>new(0.98f,0.81f,0.54f);
	protected override Vector3 Secondary=>new(0.57f,0.92f,0.70f);

	protected override void Build()
	{
		_catalog=JsonSerializer.Deserialize<Species[]>(Resources.ReadText("Data/Species.json")) ?? throw new InvalidDataException("Missing creature guide.");
		if(_catalog.Length!=32 || !_catalog.Select((entry,index)=>entry.Id==index&&entry.Vitality>0&&entry.Attack>0).All(valid=>valid))
			throw new InvalidDataException("Creature guide IDs or stats are invalid.");
		_team.Add(0);
		if(Mode==1&&LoadProfile<Journal>("PocketTamers","guide.json") is {Zone:>=0 and <6,Captured.Length:>0} saved)
		{
			var valid=saved.Captured.Where(id=>(uint)id<_catalog.Length).Distinct().ToArray();
			if(valid.Length>0) { _team.Clear();_team.AddRange(valid);_zone=saved.Zone;_lead=Math.Clamp(saved.Lead,0,_team.Count-1);_stars=Math.Clamp(saved.Stars,0,9999);_encounters=Math.Max(0,saved.Encounters);_restores++; }
		}
		Rect("Reedbank water",0,4,1102,486,new(0.11f,0.25f,0.28f),1);
		Rect("Meadow island",0,-9,1050,386,new(0.18f,0.35f,0.28f),2);
		for(int i=0;i<_land.Length;i++) _land[i]=Piece("Sedge bed",2,Vector2.Zero,new(58),Secondary,4);
		for(int i=0;i<_wild.Length;i++) _wild[i]=new(Critter("Wild reflection",Vector2.Zero,new(41),12),i==0?new(-191,-8):new(11+i%3*145,(i%2==0?1:-1)*(60+i*17)));
		_walker=Piece("Marsh naturalist",1,new(-399,-8),new(49,54),Paper,18);
		_gate=Piece("Boardwalk sign",2,new(526,0),new(36,72),Accent,9).Entity;
		_caption=Label("Field location","",0,264,16,Accent);
		_message=Label("Field guide notice","",0,-261,15,Paper);
		_battlePanel=World.CreateEntity("Marsh encounter");
		Rect("Encounter glass",0,10,870,397,new(0.08f,0.16f,0.21f),50).Entity.SetParent(_battlePanel,false);
		Rect("Ally dune",-206,-59,215,18,Secondary*0.39f,51).Entity.SetParent(_battlePanel,false);
		Rect("Wild dune",214,21,215,18,Accent*0.45f,51).Entity.SetParent(_battlePanel,false);
		_friend=Critter("Leading companion",new(-206,-2),new(126),59);_friend.Entity.SetParent(_battlePanel,false);
		_rival=Critter("Encounter species",new(214,78),new(126),59);_rival.Entity.SetParent(_battlePanel,false);
		_friendBar=Rect("Companion vitality",-206,113,176,8,Secondary,60);_friendBar.Entity.SetParent(_battlePanel,false);
		_rivalBar=Rect("Wild vitality",214,169,176,8,Accent,60);_rivalBar.Entity.SetParent(_battlePanel,false);
		_leadName=Label("Ally label","", -206,146,16,Secondary);_leadName.Entity.SetParent(_battlePanel,false);
		_wildName=Label("Wild label","",214,192,16,Accent);_wildName.Entity.SetParent(_battlePanel,false);
		for(int i=0;i<_offered.Length;i++)
		{
			float x=(i-1.5f)*178;
			_offered[i]=Rect("Tamer command",x,-133,167,32,Secondary*0.32f,55).Entity;_offered[i].SetParent(_battlePanel,false);
			Label("Tamer command name",$"{i+1} {Commands[i]}",x,-133,14,Paper).Entity.SetParent(_battlePanel,false);
		}
		_battlePanel.SetEnabled(false);
		_journalPanel=World.CreateEntity("Field guide cabinet");
		Rect("Species guide",0,-7,925,443,new(0.055f,0.12f,0.15f),75).Entity.SetParent(_journalPanel,false);
		Label("Catalog heading","REEDBANK FIELD GUIDE",0,170,25,Accent).Entity.SetParent(_journalPanel,false);
		for(int i=0;i<_dex.Length;i++)
		{
			_dex[i]=Critter("Guide specimen",new(-368+i%8*103,103-i/8*79),new(47),80);
			_dex[i].Entity.SetParent(_journalPanel,false);SetCreature(_dex[i],i,Dim*0.34f,new(47));
		}
		_journalPanel.SetEnabled(false);
		Arrive();
	}

	private SpriteRenderer Critter(string name,Vector2 at,Vector2 size,int order)=>Sprite(name,"Art/CreatureAtlas.png",at,size,order);
	private static Vector3 Hue(int id)=> (id%4) switch {0=>new(0.56f,0.94f,0.60f),1=>new(0.54f,0.82f,1),2=>new(1,0.72f,0.51f),_=>new(0.89f,0.64f,1)};
	private static void SetCreature(SpriteRenderer sprite,int id,Vector3 color,Vector2 size)
	{
		Vector2 low=new((id%8)/8f,(id/8)/4f);
		sprite.SetRegion(low,low+new Vector2(0.125f,0.25f),size);sprite.SetColor(color);
	}
	private void Arrive()
	{
		_place=new(-405,-8);_caption.Text=Habitats[_zone];
		var rng=new Random(4514+_zone*1081);
		for(int i=0;i<_land.Length;i++) Paint(_land[i],new(rng.Next(-472,502),(i%2==0?1:-1)*rng.Next(75,213)),Secondary*(0.25f+i%5*0.11f));
		var natives=_catalog.Where(entry=>entry.WildZone==_zone).ToArray();
		for(int i=0;i<_wild.Length;i++)
		{
			var wild=_wild[i];wild.Id=_zone==0&&i==0?6:natives[(i+(_zone==0?1:0))%natives.Length].Id;
			wild.Available=true;SetCreature(wild.Art,wild.Id,Hue(wild.Id),new(41));
			wild.Art.Entity.Transform.Position=wild.At;wild.Art.Entity.SetVisible(true);
		}
		Notice("MARSH TRAIL OPEN");
	}
	protected override void Simulate()
	{
		_hint-=Step;_wind+=Step;_delay-=Step;
		if(_battle)
		{
			if(_delay<=0) for(int i=0;i<Commands.Length;i++) if(Edge(49+i)) BattleMove(i);
			Hud();return;
		}
		if(Edge(258))
		{
			_journal=!_journal;_journalPanel.SetEnabled(_journal);_surveys++;
			for(int i=0;i<_dex.Length;i++) SetCreature(_dex[i],i,_team.Contains(i)?Hue(i):Dim*0.30f,new(47));
		}
		if(Edge(70)) Persist();
		if(Edge(88))
		{
			if(SaveProfile("PocketTamers","exchange.json",new Exchange(1,_team[_lead]))) { _exports++;Notice("EXCHANGE CARD EXPORTED"); }
			else Notice("EXCHANGE EXPORT FAILED");
		}
		if(Edge(73))
		{
			var incoming=LoadProfile<Exchange>("PocketTamers","exchange.json");
			if(incoming is {Version:1,Id:>=0 and <32}&& !_team.Contains(incoming.Id))
			{
				_team.Add(incoming.Id);_imports++;Notice(_catalog[incoming.Id].Name.ToUpperInvariant()+" JOINED");
			}
			else Notice("NO NEW EXCHANGE SPECIES");
		}
		if(Edge(81)) { _lead=(_lead+1)%_team.Count;Notice("LEAD  "+_catalog[_team[_lead]].Name.ToUpperInvariant()); }
		if(!_journal)
		{
			var motion=Unit(Drive());
			_place=Vector2.Clamp(_place+motion*(241*Step),new(-535,-203),new(536,203));
			_walker.Entity.Transform.Position=_place;if(motion.X!=0) _walker.FlipX=motion.X<0;
			for(int i=0;i<_wild.Length;i++)
			{
				var wild=_wild[i];if(!wild.Available) continue;
				Vector2 at=wild.At+new Vector2(MathF.Sin(_wind*1.8f+i)*8,MathF.Cos(_wind*2+i)*5);
				wild.Art.Entity.Transform.Position=at;
				if(_delay<=0&&Near(_place,at,40)) { OpenBattle(i);break; }
			}
			if(_place.X>508 && Math.Abs(_place.Y)<69 && !_battle)
			{
				if(_zone==5&&_team.Count>=10) { Persist();Finish("FIELD GUIDE CERTIFIED"); }
				else { _zone=(_zone+1)%Habitats.Length;Arrive();Sound("Start"); }
			}
		}
		Hud();
	}
	private void OpenBattle(int index)
	{
		_wildIndex=index;_battle=true;_battlePanel.SetEnabled(true);_encounters++;_seen++;_round=0;
		var ally=_catalog[_team[_lead]];var wild=_catalog[_wild[index].Id];
		_ownLife=ally.Vitality+Math.Min(_stars,12);_wildLife=wild.Vitality;
		SetCreature(_friend,ally.Id,Hue(ally.Id),new(126));SetCreature(_rival,wild.Id,Hue(wild.Id),new(126));
		_leadName.Text=ally.Name.ToUpperInvariant()+"  "+ally.Element;
		_wildName.Text=wild.Name.ToUpperInvariant()+"  "+wild.Element;
		Prompt("1 PULSE   2 REST   3 TAME BELOW HALF   4 FLEE");
		Notice("A WILD "+wild.Name.ToUpperInvariant()+" APPROACHES");
		_delay=0.22f;Sound("Start");
	}
	private void BattleMove(int command)
	{
		var encounter=_wild[_wildIndex];var animal=_catalog[encounter.Id];var own=_catalog[_team[_lead]];
		if(command==3) { Leave("RETURNED TO THE TRAIL");return; }
		_round++;_delay=0.33f;
		if(command==0)
		{
			_wildLife-=own.Attack+3+_stars/3;_spells++;
			if(_wildLife<=0) { _stars++;_wins++;FinishWild("FIELD STUDY COMPLETE");return; }
			Notice("PULSE LANDED");Sound("Hit",0.41f);
		}
		else if(command==1)
		{
			_ownLife=Math.Min(own.Vitality+Math.Min(_stars,12),_ownLife+7);Notice("COMPANION RESTORED");
		}
		else
		{
			bool calm=_wildLife*2<=animal.Vitality;
			if(calm&&(_wildLife*3<=animal.Vitality||_random.Next(4)!=0))
			{
				if(!_team.Contains(animal.Id)) _team.Add(animal.Id);
				_tamed++;_stars++;FinishWild(animal.Name.ToUpperInvariant()+" JOINED");return;
			}
			Notice(calm?"IT BROKE FREE":"LOWER ITS VITALITY FIRST");
		}
		_ownLife-=command==1?2:Math.Max(2,animal.Attack/2);
		if(_ownLife<=0) { _place=new(-401,-8);Leave("TEAM RESTED AT THE BOARDWALK");Sound("Miss"); }
	}
	private void FinishWild(string text)
	{
		var wild=_wild[_wildIndex];wild.Available=false;wild.Art.Entity.SetVisible(false);
		Leave(text);Sound("Clear");
	}
	private void Leave(string text)
	{
		_battle=false;_battlePanel.SetEnabled(false);_wildIndex=-1;_delay=1.25f;
		Prompt(Controls+"   P PAUSE");Notice(text);
	}
	private void Hud()
	{
		if(_hint<=0) _message.Text="";
		if(_battle)
		{
			int max=_catalog[_team[_lead]].Vitality+Math.Min(_stars,12);
			_friendBar.SetRegion(Vector2.Zero,Vector2.One,new(Math.Max(2,176*_ownLife/(float)max),8));
			_rivalBar.SetRegion(Vector2.Zero,Vector2.One,new(Math.Max(2,176*_wildLife/(float)_catalog[_wild[_wildIndex].Id].Vitality),8));
		}
		Status(0,$"HABITAT {_zone+1}/6");
		Status(1,$"GUIDE {_team.Count:00}/32");
		Status(2,_battle?$"TURN {_round:00}   VITAL {_ownLife:00}":$"STARS {_stars:00}   SEEN {_seen:00}");
	}
	private void Persist()
	{
		if(SaveProfile("PocketTamers","guide.json",new Journal(_zone,_lead,_team.ToArray(),_stars,_encounters))) { _saves++;Notice("FIELD GUIDE SAVED"); }
		else Notice("SAVE FAILED");
	}
	private void Notice(string text) { _hint=2.55f;_message.Text=text; }
	protected override object Snapshot()=>new { Zone=_zone,Battle=_battle,Seen=_seen,Spells=_spells,Encounters=_encounters,Turns=_round,Caught=_tamed,Owned=_team.Count,WildLife=_wildLife,Guide=_journal,Opens=_surveys,Exports=_exports,Imports=_imports,Saves=_saves,Restored=_restores,Wins=_wins };
}
