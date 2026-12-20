using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class DriftRocks : ArcadeGame
{
	private const int OreLayer = 4, SaucerLayer = 5;
	private const uint Targets = (1u << OreLayer) | (1u << SaucerLayer);
	private static readonly Vector2 Extent = new(568, 255);
	private static readonly float[] Radius = [14, 25, 44];
	private static readonly Vector2[] Entry = [new(0, 180), new(-430, 123), new(443, -79), new(-353, -187), new(305, 201)];
	private static readonly Vector2[] Jumps = [new(-334, -142), new(330, -158), new(-320, 157), new(309, 143), new(0, -112)];
	private readonly List<Ore> _ore = new(28);
	private readonly Pulse[] _pulses = new Pulse[26];
	private readonly Dictionary<Entity, Ore> _byEntity = [];
	private Entity _ship, _shipArt, _saucer, _exhaust;
	private RigidBody2D _shipBody = null!, _saucerBody = null!;
	private TextRenderer _cue = null!;
	private Vector2 _saucerPosition;
	private float _heading, _shot, _jump, _grace, _time, _enemyShot, _delay;
	private int _sector, _hulls, _score, _splits, _hits, _wraps, _jumps, _saucers, _queries, _thrust;
	private bool _saucerArrived, _saucerActive, _hopHeld;
	private sealed record Ore(Entity Entity, RigidBody2D Body, Entity Art, int Size, Vector2 Velocity, float Spin)
	{
		internal Vector2 Position;
		internal float Angle;
	}
	private sealed class Pulse(Entity entity, SpriteRenderer art)
	{
		internal readonly Entity Entity = entity;
		internal readonly SpriteRenderer Art = art;
		internal Vector2 Position, Velocity;
		internal float Age;
		internal bool Enemy;
	}
	protected override string Title => "Drift Rocks";
	protected override string Subtitle => "ORCHID BELT SALVAGE";
	protected override string Brief => "CLEAR THREE SECTORS / TRUST YOUR MOMENTUM";
	protected override string Controls => "A / D TURN    W THRUST    SPACE CUT    X JUMP";
	protected override string[] Modes => ["CONVOY / 4 HULLS", "RED BELT / 3 HULLS"];
	protected override Vector3 Accent => new(0.96f, 0.61f, 1);
	protected override Vector3 Secondary => new(1, 0.73f, 0.40f);

	protected override void Build()
	{
		_ship = World.CreateEntity("Cutter body");
		_shipBody = Ball(_ship, 14, 0, mask: 0);
		_shipArt = Sprite("Orchid cutter", "Art/Piece1.png", Vector2.Zero, new(54), 16, Paper).Entity;
		_exhaust = Rect("Drive glow", 0, 0, 8, 20, Accent, 14).Entity;
		_saucer = Sprite("Survey saucer", "Art/Piece3.png", Vector2.Zero, new(62, 41), 12, Secondary).Entity;
		_saucerBody = Circle(_saucer, 24, SaucerLayer);
		_saucer.SetEnabled(false);
		for (int i = 0; i < _pulses.Length; i++)
		{
			var art = Sprite("Pulse pool", "Art/Piece0.png", Vector2.Zero, new(12), 17, Paper);
			art.Entity.SetVisible(false);
			_pulses[i] = new Pulse(art.Entity, art);
		}
		_cue = Label("Mining sector", "", 0, 232, 20, Accent);
		_hulls = Mode == 0 ? 4 : 3;
		BeginSector();
	}

	private void BeginSector()
	{
		_sector++;
		_time = 0;
		_delay = 0.7f;
		_saucerArrived = _saucerActive = false;
		_saucer.SetEnabled(false);
		_shipBody.SetPosition(new(0, -80));
		_ship.Transform.Position = new(0, -80);
		_shipBody.LinearVelocity = Vector2.Zero;
		_heading = 0;
		_grace = 1.4f;
		for (int i = 0; i < _sector + 2; i++)
		{
			Vector2 velocity = i == 0 ? new(8, -12) :
				Vector2.Normalize(new Vector2(-MathF.Sign(Entry[i].X), i % 2 == 0 ? 0.67f : -0.56f)) * (43 + i * 13 + Mode * 24);
			SpawnOre(Entry[i], 2, velocity);
		}
		foreach (var shot in _pulses) Hide(shot);
		_cue.Text = $"SECTOR {_sector} / 3";
		Hud();
	}

	private static RigidBody2D Circle(Entity entity, float radius, int layer)
	{
		var body = entity.AddComponent<RigidBody2D>(value => value.Configure(BodyType.Kinematic));
		entity.AddComponent<CircleCollider2D>(shape => { shape.Configure(radius); shape.Layer = layer; shape.CollidesWith = 0; });
		return body;
	}
	private void SpawnOre(Vector2 point, int size, Vector2 velocity)
	{
		var root = World.CreateEntity("Ore collision");
		root.Transform.Position = Wrap(point);
		var body = Circle(root, Radius[size], OreLayer);
		var art = Sprite("Olivine facet", "Art/Piece2.png", Vector2.Zero, new(Radius[size] * 2.22f), 8, Accent * (0.75f + size * 0.12f)).Entity;
		art.SetParent(root, false);
		var ore = new Ore(root, body, art, size, velocity, velocity.X * 0.49f) { Position = Wrap(point) };
		_ore.Add(ore);
		_byEntity.Add(root, ore);
	}
	private static Vector2 Wrap(Vector2 p) => new(
		p.X > Extent.X ? p.X - 2 * Extent.X : p.X < -Extent.X ? p.X + 2 * Extent.X : p.X,
		p.Y > Extent.Y ? p.Y - 2 * Extent.Y : p.Y < -Extent.Y ? p.Y + 2 * Extent.Y : p.Y);
	private Vector2 Heading()
	{
		float r = _heading * MathF.PI / 180;
		return new(-MathF.Sin(r), MathF.Cos(r));
	}
	protected override void Tick(float dt)
	{
		float oldTime = _time;
		_time += dt;
		if (_delay > 0)
		{
			_delay -= dt;
			if (_delay <= 0) _cue.Text = "";
		}
		_grace -= dt; _jump -= dt; _shot -= dt;
		float turn = Math.Clamp(Axis(1, 0) + Axis(5, 4), -1, 1);
		_heading = MathF.IEEERemainder(_heading + turn * dt * 212, 360);
		Vector2 facing = Heading();
		Vector2 position = _ship.Transform.Position;
		Vector2 wrapped = Wrap(position);
		if (wrapped != position)
		{
			position = wrapped;
			_shipBody.SetPosition(position);
			_wraps++;
		}
		bool thrust = Held(2) > 0 || Held(6) > 0;
		if (thrust) _thrust++;
		Vector2 velocity = _shipBody.LinearVelocity;
		velocity = (velocity + (thrust ? facing * (365 * dt) : Vector2.Zero)) * MathF.Exp(-0.18f * dt);
		if (velocity.LengthSquared() > 395 * 395) velocity = Vector2.Normalize(velocity) * 395;
		_shipBody.LinearVelocity = velocity;
		bool hopping = Input.GetKey(88);
		if (hopping && !_hopHeld && _jump <= 0) position = Jump(position, facing);
		_hopHeld = hopping;
		_shipArt.Transform.State = new() { Position = position, Rotation = _heading, Scale = Vector2.One };
		_shipArt.SetVisible(_grace <= 0 || (int)(_grace * 12) % 2 == 0);
		_exhaust.SetVisible(thrust);
		if (thrust) _exhaust.Transform.State = new() { Position = position - facing * 29, Rotation = _heading, Scale = Vector2.One };
		if (Fire && _shot <= 0 && _delay <= 0)
		{
			if (Shoot(position + facing * 22, facing * 690 + velocity * 0.46f, false)) Sound("Tap", 0.36f);
			_shot = 0.16f;
		}
		foreach (var rock in _ore)
		{
			rock.Position = Wrap(rock.Position + rock.Velocity * dt);
			rock.Body.SetPosition(rock.Position);
			rock.Angle += rock.Spin * dt;
			rock.Art.Transform.Rotation = rock.Angle;
		}
		MoveSaucer(dt, position);
		UpdatePulses(dt, position);
		if (!Playing) return;
		if (_grace <= 0 && World.OverlapCircle(position, 13, Span<Entity>.Empty, layers: Targets) > 0) Damage();
		if (!Playing) return;
		if (_ore.Count == 0 && _saucerArrived && !_saucerActive)
		{
			if (_sector == 3) Finish("CONVOY CLEARED");
			else { Sound("Clear"); BeginSector(); }
		}
		if ((int)(oldTime * 5) != (int)(_time * 5)) Hud();
	}
	private Vector2 Jump(Vector2 old, Vector2 direction)
	{
		for (int i = 0; i < Jumps.Length; i++)
		{
			Vector2 candidate = Jumps[(_jumps + i) % Jumps.Length];
			_queries++;
			if (World.CastCircle(candidate, 34, direction * 28, out _, layers: Targets)) continue;
			_shipBody.SetPosition(candidate);
			_shipBody.LinearVelocity *= 0.35f;
			_jump = 5;
			_grace = 0.7f;
			_jumps++;
			Sound("Start");
			return candidate;
		}
		Sound("Miss", 0.42f);
		_jump = 0.75f;
		return old;
	}
	private void MoveSaucer(float dt, Vector2 target)
	{
		if (!_saucerArrived && _time >= 5)
		{
			_saucerArrived = _saucerActive = true;
			_saucerPosition = new(-550, 164);
			_saucer.SetEnabled(true);
			_enemyShot = 0.8f;
			Sound("Start", 0.38f);
		}
		if (!_saucerActive) return;
		_saucerPosition.X = Wrap(_saucerPosition + new Vector2((123 + Mode * 25) * dt, 0)).X;
		_saucerPosition.Y = 136 + 56 * MathF.Sin(_time * 1.45f);
		_saucerBody.SetPosition(_saucerPosition);
		if ((_enemyShot -= dt) > 0) return;
		Vector2 delta = target - _saucerPosition;
		if (delta.LengthSquared() > 1) Shoot(_saucerPosition, Vector2.Normalize(delta) * 252, true);
		_enemyShot = Mode == 0 ? 1.65f : 1.15f;
	}
	private bool Shoot(Vector2 p, Vector2 velocity, bool enemy)
	{
		foreach (var shot in _pulses)
		{
			if (shot.Age > 0) continue;
			shot.Position = p; shot.Velocity = velocity; shot.Enemy = enemy; shot.Age = enemy ? 2.6f : 0.9f;
			shot.Entity.Transform.Position = p;
			shot.Art.SetColor(enemy ? Secondary : Paper);
			shot.Entity.SetVisible(true);
			return true;
		}
		return false;
	}
	private static void Hide(Pulse shot) { shot.Age = 0; shot.Entity.SetVisible(false); }
	private void UpdatePulses(float dt, Vector2 ship)
	{
		foreach (var shot in _pulses)
		{
			if (shot.Age <= 0) continue;
			shot.Age -= dt;
			Vector2 travel = shot.Velocity * dt;
			Vector2 point = Wrap(shot.Position + travel);
			if (!shot.Enemy && World.CastCircle(shot.Position, 4, travel, out var hit, layers: Targets))
			{
				Hit(hit.Entity);
				Hide(shot);
				continue;
			}
			if (shot.Enemy && _grace <= 0 && Vector2.DistanceSquared(point, ship) < 21 * 21)
			{
				Damage();
				Hide(shot);
				if (!Playing) return;
				continue;
			}
			if (shot.Age <= 0) { Hide(shot); continue; }
			shot.Position = point;
			shot.Entity.Transform.Position = point;
		}
	}
	private void Hit(Entity entity)
	{
		if (entity == _saucer && _saucerActive)
		{
			_saucerActive = false;
			_saucer.SetEnabled(false);
			_saucers++;
			_score += 450;
			Sound("Clear", 0.6f);
		}
		else if (_byEntity.Remove(entity, out var rock))
		{
			_ore.Remove(rock);
			entity.SetEnabled(false);
			entity.Destroy();
			_hits++;
			_score += (3 - rock.Size) * 90;
			if (rock.Size > 0)
			{
				var branch = Vector2.Normalize(new Vector2(-rock.Velocity.Y, rock.Velocity.X)) * (58 + 13 * Mode);
				SpawnOre(rock.Position - branch * 0.21f, rock.Size - 1, rock.Velocity + branch);
				SpawnOre(rock.Position + branch * 0.21f, rock.Size - 1, rock.Velocity - branch);
				_splits++;
			}
			Sound("Break", 0.55f);
		}
		Hud();
	}
	private void Damage()
	{
		_hulls--;
		_grace = 1.8f;
		Sound("Miss");
		Hud();
		if (_hulls == 0) Finish("CUTTER LOST");
	}
	private void Hud()
	{
		Status(0, $"SECTOR {_sector} / 3   HULL {_hulls}");
		Status(1, $"SALVAGE {_score:00000}");
		Status(2, $"ORE {_ore.Count:00}   JUMP {(_jump <= 0 ? "READY" : $"{_jump:0.0}")}");
	}
	protected override object Snapshot()
	{
		Vector2 p = _ship.Transform.Position;
		return new { Sector = _sector, X = p.X, Y = p.Y, Speed = _shipBody.LinearVelocity.Length(), Angle = _heading, Hulls = _hulls,
			Splits = _splits, Ore = _ore.Count, Hits = _hits, Wraps = _wraps, Jumps = _jumps, JumpQueries = _queries, Saucer = _saucerActive,
			Saucers = _saucers, Thrust = _thrust, Elapsed = _time };
	}
}
