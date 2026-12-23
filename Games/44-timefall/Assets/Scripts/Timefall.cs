using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class Timefall : TierFiveGame
{
	private enum Phase { Walk, Dialogue, Choose, Resolve }
	private static readonly string[] Eras = ["IVORY HOUR","GLASS TIDE","EMBER NOON","LAST MERIDIAN"];
	private static readonly string[] Team = ["VES","TOLL","NIX"];
	private static readonly string[] Moves = ["STRIKE","CHIME","BRACE","TRIAD"];
	private static readonly string[] Lines =
	[
		"ASTRONOMER  THE CLOCK HAS LOST ITS DAWN",
		"NIX  WE CAN PRESERVE THIS HOUR OR REWRITE IT",
		"1 PRESERVE THE RECORD     2 REWRITE THE HOUR"
	];
	private sealed class Echo(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 At;
		public int Hull, Maximum;
	}
	private readonly SpriteRenderer[] _party = new SpriteRenderer[3], _sigils = new SpriteRenderer[18], _choice = new SpriteRenderer[4];
	private readonly Echo[] _foes = new Echo[6];
	private readonly int[] _life = [9,8,8];
	private TextRenderer _line = null!, _subject = null!, _moves = null!;
	private Entity _npc, _door, _stageEffects, _spark;
	private Vector2 _position, _heading = Vector2.UnitX, _focus;
	private Phase _phase;
	private int _era, _active, _actor, _dialogueLine, _choiceNumber, _meter, _ether = 9, _oath, _branch, _talks, _encounters, _rounds, _combos, _wins, _effects;
	private float _await, _time, _hint, _glow;
	private bool _committed;

	protected override string Title => "Timefall";
	protected override string Subtitle => "THE FOUR MERIDIANS";
	protected override string Brief => "MEET THE ASTRONOMER / LINK YOUR TEAM / CHOOSE THE NEXT DAWN";
	protected override string Controls => "WASD MOVE   E TALK   1-4 COMMANDS IN BATTLE";
	protected override string[] Modes => ["MERIDIAN STORY","FRACTURED HOURS"];
	protected override Vector3 Accent => new(0.88f,0.72f,0.98f);
	protected override Vector3 Secondary => new(0.53f,0.91f,0.81f);

	protected override void Build()
	{
		Rect("Era field",0,6,1106,481,new(0.14f,0.12f,0.23f),1);
		for (int i=0; i<11; i++) Rect("Astral inlay",-504+i*99,3,2,472,Accent*0.22f,2);
		for (int i=0; i<9; i++) Rect("Astral inlay",0,-216+i*55,1101,2,Secondary*0.17f,2);
		for (int i=0; i<_sigils.Length; i++) _sigils[i] = Piece("Era ornament",2,Vector2.Zero,new(53,48),Accent,5);
		Vector3[] crewColors = [Paper,Secondary,new(1,0.68f,0.52f)];
		for (int i=0;i<_party.Length;i++)
			_party[i]=Piece("Meridian keeper",1,Vector2.Zero,new(50,57),crewColors[i],19-i);
		for (int i=0;i<_foes.Length;i++) _foes[i]=new(Piece("Fractured echo",3,Vector2.Zero,new(48),Accent,13));
		_npc=Piece("Astronomer",1,new(-426,45),new(54,59),new(1,0.83f,0.49f),15).Entity;
		_door=Piece("Meridian relay",2,new(526,-4),new(48,91),Secondary,8).Entity;
		_spark=Piece("Chain contact",0,Vector2.Zero,new(45),Paper,27).Entity;
		_subject=Label("Era subtitle","",0,258,17,Accent);
		_line=Label("Dialogue captions","",0,-238,16,Paper);
		_moves=Label("Battle choices","",0,-272,15,Secondary);
		_stageEffects=World.CreateEntity("Battle controls");
		for(int i=0;i<_choice.Length;i++)
		{
			float x=(i-1.5f)*194;
			_choice[i]=Rect("Command plate",x,-184,187,30,Accent*0.35f,41);
			_choice[i].Entity.SetParent(_stageEffects,false);
			Label("Command label",$"{i+1}  {Moves[i]}",x,-184,14,Paper).Entity.SetParent(_stageEffects,false);
		}
		_stageEffects.SetEnabled(false);
		EnterEra();
	}
	private void EnterEra()
	{
		_era++; _time=0; _subject.Text=Eras[_era-1]; _position=new(-392,-7); _committed=false;
		SetPhase(Phase.Walk);
		_npc.SetVisible(true);
		var rng=new Random(4442+_era*137);
		for (int i=0;i<_sigils.Length;i++)
			Paint(_sigils[i],new(rng.Next(-497,503),(i%2==0?1:-1)*rng.Next(77,211)),Accent*(0.24f+i%4*0.09f));
		for (int i=0;i<_foes.Length;i++)
		{
			var foe=_foes[i]; foe.Maximum=foe.Hull=i<_era+2? 11+_era*2+Mode*2 : 0;
			foe.At=new(-115+i%3*107,(i/3-0.5f)*108+(i%3)*21);
			Paint(foe.Art,foe.At,i%2==0? Accent : new(1,0.54f,0.64f),foe.Hull>0);
		}
		_choiceNumber=0; _meter=0;
		for(int i=0;i<_life.Length;i++) _life[i]=Math.Max(4,_life[i]);
		Notice("E TALK NEAR THE ASTRONOMER");
	}
	private void SetPhase(Phase state)
	{
		_phase=state;
		bool combat=state is Phase.Choose or Phase.Resolve;
		_stageEffects.SetEnabled(combat);
		_moves.Text=combat?"CHIME COSTS ETHER   TRIAD NEEDS 2 LINKS":"";
		Prompt(combat?"1 STRIKE   2 CHIME   3 BRACE   4 TRIAD   P PAUSE":Controls+"   P PAUSE");
	}
	protected override void Simulate()
	{
		_time+=Step; _hint-=Step; _glow-=Step;
		_spark.SetVisible(_glow>0);
		for(int i=0;i<_foes.Length;i++)
		{
			var echo=_foes[i]; if(echo.Hull<=0) continue;
			echo.Art.Entity.Transform.Position=echo.At+new Vector2(0,MathF.Sin(_time*3+i)*5);
		}
		switch(_phase)
		{
			case Phase.Walk:
				Vector2 direction=Unit(Drive());
				if(direction!=Vector2.Zero) _heading=direction;
				_position=Vector2.Clamp(_position+direction*(229*Step),new(-528,-211),new(534,214));
				if(Edge(69)&&Near(_position,new(-426,45),105))
				{
					if (_committed) Notice("THE MERIDIAN HAS RECORDED YOUR CHOICE");
					else { _talks++; _choiceNumber=0; _dialogueLine=0; SetPhase(Phase.Dialogue); _line.Text=Lines[0]; Sound("Start"); }
				}
				else
				{
					int target=Array.FindIndex(_foes, foe=>foe.Hull>0&&Near(foe.At,_position,104));
					if(target>=0) BeginBattle(target);
					else if(_foes.All(foe=>foe.Hull<=0)&&_position.X>504&&Math.Abs(_position.Y)<82)
					{
						if(_era==4) Finish(_oath>=2?"THE DAWN PRESERVED":_oath<=-2?"A DIFFERENT DAWN":"THE SHARED MERIDIAN");
						else { Sound("Clear"); EnterEra(); }
					}
				}
				break;
			case Phase.Dialogue:
				bool advance=Edge(69)||Edge(257);
				if(advance&&_dialogueLine<2) { _dialogueLine++; _line.Text=Lines[_dialogueLine]; _effects++; }
				if(_dialogueLine==2&&(Edge(49)||Edge(50)))
				{
					int choice=Key(49)?1:-1; _oath+=choice; _branch++; _committed=true; _ether=Math.Min(12,_ether+2);
					SetPhase(Phase.Walk); Notice(choice>0?"THE RECORD WILL BE KEPT":"THE HOUR WILL BE REWRITTEN");
				}
				break;
			case Phase.Choose:
				for(int i=0;i<Moves.Length;i++) if(Edge(49+i)) ResolveMove(i);
				break;
			case Phase.Resolve:
				if((_await-=Step)<=0) EndRound();
				break;
		}
		if(_phase!=Phase.Dialogue&&_hint<=0) _line.Text="";
		bool cleared=_foes.All(foe=>foe.Hull<=0);
		_door.GetComponent<SpriteRenderer>()!.SetColor(cleared?Secondary:Accent*0.40f);
		for(int i=0;i<_party.Length;i++)
		{
			var art=_party[i];
			Vector2 at=_phase is Phase.Choose or Phase.Resolve
				? _focus+new Vector2(-181-i*34,(i-1)*62)
				: _position+new Vector2(-i*40,i%2==0?i*16:-28);
			art.Entity.Transform.Position=Vector2.Lerp(art.Entity.Transform.Position,at,Step*12);
			art.FlipX=_heading.X<0; art.Entity.SetVisible(_life[i]>0);
		}
		Status(0,$"ERA {_era}/4   {(_phase is Phase.Choose or Phase.Resolve? Team[_actor] : "FATE")}");
		Status(1,$"PARTY {_life[0]}-{_life[1]}-{_life[2]}");
		Status(2,_phase is Phase.Choose or Phase.Resolve?$"LINK {_meter}   ETHER {_ether}":cleared?"RELAY OPEN":"MERIDIAN FIELD");
	}
	private void BeginBattle(int target)
	{
		_encounters++; _active=target; _focus=_foes[_active].At; _actor=Array.FindIndex(_life, life=>life>0);
		SetPhase(Phase.Choose); Notice("AN ECHO MATERIALIZED  CHOOSE A COMMAND"); Sound("Start");
	}
	private void ResolveMove(int index)
	{
		if(index==1&&_ether<2 || index==3&&_meter<2) { Notice("COMMAND NEEDS MORE ENERGY"); return; }
		_choiceNumber=index;
		int damage=index switch{0=>3,1=>5,3=>9,_=>0};
		if(index==1) _ether-=2;
		if(index==3) { _combos++; _meter=0; }
		else _meter=Math.Min(3,_meter+1);
		if(index==2) _life[_actor]=Math.Min(9,_life[_actor]+2);
		if(damage>0)
		{
			var echo=_foes[_active];
			echo.Hull-=damage; echo.Art.Entity.SetVisible(echo.Hull>0); _spark.Transform.Position=echo.At; _glow=0.36f;
		}
		_rounds++; _effects++; _await=0.42f; SetPhase(Phase.Resolve);
		Notice($"{Team[_actor]}  {Moves[index]}"); Sound(index==3?"Clear":"Hit",0.46f);
	}
	private void EndRound()
	{
		if(_foes[_active].Hull<=0)
		{
			_wins++; _ether=Math.Min(12,_ether+1); _position=_focus+new Vector2(24,80);
			SetPhase(Phase.Walk); Notice("ECHO RETIRED"); Sound("Clear"); return;
		}
		if(_choiceNumber!=2&&(_rounds%2==0||Mode!=0)) _life[_actor]=Math.Max(0,_life[_actor]-1);
		if(_life.All(life=>life<=0)) { Finish("MERIDIAN BROKEN"); return; }
		do { _actor=(_actor+1)%_life.Length; } while(_life[_actor]<=0);
		SetPhase(Phase.Choose); Notice($"{Team[_actor]}  CHOOSE A COMMAND");
	}
	private void Notice(string text) { _line.Text=text; _hint=2.6f; }
	protected override object Snapshot()=>new { Era=_era, Phase=_phase.ToString(), Talks=_talks, Choices=_branch, Encounters=_encounters, Turns=_rounds, Links=_meter, Combos=_combos, Wins=_wins, StoryEffects=_effects };
}
