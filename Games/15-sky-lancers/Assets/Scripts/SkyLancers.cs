using Lion.Engine;
using System.Numerics;

namespace LionArcade;

public sealed class SkyLancers : TierTwoGame
{
	private readonly List<Rider> _riders = new(8);
	private readonly List<Egg> _eggs = new(8);
	private Entity _pilot, _art;
	private RigidBody2D _flight = null!;
	private float _cooldown, _safe, _seconds;
	private int _wave, _lives, _eggsGathered, _jousts, _flaps, _wraps;
	private sealed record Rider(Entity Body, Entity Art, RigidBody2D Motion, int Lane) { public float Clock; }
	private sealed record Egg(Entity Art, Vector2 Landing) { public float Age; }
	protected override string Title => "Sky Lancers";
	protected override string Subtitle => "CIRRUS KEEL TOURNAMENT";
	protected override string Brief => "FLAP FOR HEIGHT / COLLECT EGGS BEFORE THEY HATCH";
	protected override string Controls => "A / D DRIFT   SPACE FLAP";
	protected override string[] Modes => ["TAILWIND / 5 RIDERS","GALE / 3 RIDERS"];
	protected override Vector3 Accent => new(1,0.79f,0.48f);
	protected override Vector3 Secondary => new(0.6f,0.9f,1);
	protected override void Build()
	{
		var scene = World; scene.Gravity = new(0,-5.4f);
		Runway(0,-251,1160);
		Runway(-349,-58,191); Runway(324,44,205); Runway(-34,129,176);
		_pilot = World.CreateEntity("Lancer physics");
		_pilot.Transform.Position = new(-200,-173);
		_flight = Ball(_pilot,19,0.12f);
		_art = Piece("Cirrus glider",1,Vector2.Zero,new(53,38),Accent,15).Entity;
		_art.SetParent(_pilot,false);
		_pilot.AddBehaviour<Impact>().Began = Joust;
		_lives = Mode == 0 ? 5 : 3;
		BeginFlight();
	}
	private void Runway(float x,float y,float width)
	{
		var deck=Rect("Cloud jetty",x,y,width,18,Secondary*0.53f,5).Entity;
		Box(deck,new(width,18),BodyType.Static,0.11f);
		for(float p=x-width/2+22;p<x+width/2;p+=48) Rect("Jetty trim",p,y+2,15,3,Secondary*0.7f,6);
	}
	private void BeginFlight()
	{
		_wave++; _safe=1.3f;
		for(int i=0;i<_wave+1;i++) Spawn(new(125+i*83,159-i*19),i);
		Hud();
	}
	private void Spawn(Vector2 p,int lane)
	{
		var body = World.CreateEntity("Rival glider physics");
		body.Transform.Position=p;
		var flight=Ball(body,18,0.13f);
		var art=Piece("Gale glider",3,Vector2.Zero,new(52,36),Secondary,11).Entity;
		art.SetParent(body,false);
		_riders.Add(new Rider(body,art,flight,lane){Clock=0.3f+lane*0.37f});
	}
	protected override void Simulate()
	{
		_cooldown-=Step; _safe-=Step; _seconds+=Step;
		Vector2 p=_pilot.Transform.Position, v=_flight.LinearVelocity;
		float steering=Drive().X;
		v.X=Math.Clamp(v.X*MathF.Exp(-1.2f*Step)+steering*680*Step,-311,311);
		_flight.LinearVelocity=v;
		if (Fire && _cooldown <= 0)
		{
			_flight.ApplyImpulse(new Vector2(0,Math.Max(65,255-v.Y))*_flight.Mass);
			_cooldown=0.26f; _flaps++; Sound("Tap",0.47f);
		}
		if(WrapBody(_pilot,_flight)) _wraps++;
		_art.Transform.Rotation = Math.Clamp(v.X*0.067f,-20,20);
		foreach(var rider in _riders)
		{
			Vector2 rp=rider.Body.Transform.Position, rv=rider.Motion.LinearVelocity;
			float goal = p.X + MathF.Sin(_seconds*1.1f+rider.Lane)*137;
			rv.X=MoveTowards(rv.X,Math.Clamp((goal-rp.X)*2,-218,218),310*Step);
			rider.Motion.LinearVelocity=rv;
			rider.Art.Transform.Rotation=Math.Clamp(rv.X*0.084f,-19,19);
			if((rider.Clock-=Step)<=0)
			{
				if(rp.Y<Math.Clamp(p.Y+52,-185,174)) rider.Motion.ApplyImpulse(new Vector2(0,220-rv.Y)*rider.Motion.Mass);
				rider.Clock=0.28f+0.05f*rider.Lane;
			}
			WrapBody(rider.Body,rider.Motion);
		}
		for(int i=_eggs.Count-1;i>=0;i--)
		{
			var egg=_eggs[i]; egg.Age+=Step;
			var ep=egg.Art.Transform.Position;
			ep.Y=MoveTowards(ep.Y,egg.Landing.Y,160*Step);
			egg.Art.Transform.Position=ep;
			bool collect=Vector2.DistanceSquared(ep,p)<36*36;
			if(!collect && egg.Age<7) continue;
			egg.Art.Destroy(); _eggs.RemoveAt(i);
			if(collect){ _eggsGathered++; Sound("Clear",0.55f); Hud(); }
			else Spawn(ep+new Vector2(0,54),i);
		}
		if(_riders.Count+_eggs.Count==0)
		{
			if(_wave==3) Finish("KEEL CHAMPION"); else BeginFlight();
		}
	}
	private static bool WrapBody(Entity entity,RigidBody2D body)
	{
		Vector2 p=entity.Transform.Position;
		float x=Wrap(p.X,568);
		if(p.Y>245) { body.SetPosition(new(x,245)); var v=body.LinearVelocity; v.Y=Math.Min(0,v.Y); body.LinearVelocity=v; }
		else if(x!=p.X) body.SetPosition(new(x,p.Y));
		return x!=p.X;
	}
	private void Joust(Entity other)
	{
		if(!Playing) return;
		int index=_riders.FindIndex(item=>item.Body==other);
		if(index<0) return;
		var rider=_riders[index];
		Vector2 p=_pilot.Transform.Position,o=other.Transform.Position;
		float height=p.Y-o.Y;
		if(height>8)
		{
			_riders.RemoveAt(index);
			other.SetEnabled(false); other.Destroy();
			var egg=Piece("Gale egg",0,o,new(24,29),Accent,10).Entity;
			_eggs.Add(new(egg,new(o.X,-211)));
			_jousts++; Sound("Break"); Hud();
		}
		else if(height < -8 && _safe<=0)
		{
			_lives--; _safe=1.35f; Sound("Miss"); Hud();
			if(_lives==0) Finish("FLIGHT LOST");
			else { _flight.SetPosition(new(-402,-187)); _flight.LinearVelocity=Vector2.Zero; }
		}
	}
	private void Hud()
	{
		Status(0,$"HEAT {_wave} / 3  RIDERS {_lives}"); Status(1,$"JOUSTS {_jousts:00}"); Status(2,$"EGGS {_eggsGathered:00}");
	}
	protected override object Snapshot() => new { Heat=_wave, Flaps=_flaps, Wraps=_wraps, Jousts=_jousts, Eggs=_eggs.Count, Gathered=_eggsGathered, X=_pilot.Transform.Position.X,Y=_pilot.Transform.Position.Y };
}
