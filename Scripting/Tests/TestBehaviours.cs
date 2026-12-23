using System.Numerics;
using System.Runtime.InteropServices;
using Lion.Engine;

namespace Lion.Scripting.Tests;

public abstract class AuthoringBase : Behaviour
{
	[Editable] private int _count = 3;
	protected int Count => _count;
}

public sealed class AuthoringProbe : AuthoringBase
{
	[Editable] private float _speed = 12.0f;
	[Editable] public bool Running = true;
	[Editable] public string Message = "Lion café 🦁";
	[Editable] public Vector2 Offset = new(2, 4);
	public override void OnAwake()
	{
		Transform.Position = new Vector2(_speed, Message.Length);
		Transform.Rotation = Count;
		Transform.Scale = Offset;
	}
	public override void OnUpdate(float deltaTime)
	{
		if (Running) { _speed += deltaTime; }
		Transform.Position = new Vector2(_speed, 0);
	}
}

public sealed class LifecycleProbe : Behaviour
{
	public override void OnAwake()
	{
		if (!Entity.IsValid || default(Entity).IsValid || Marshal.SizeOf<TransformState>() != 20)
		{
			throw new InvalidOperationException("Entity or Transform ABI validation failed.");
		}
		Transform.State = new TransformState { Position = new Vector2(1, 2), Rotation = 3, Scale = Vector2.One };
		Task.Run(() =>
		{
			try { _ = Entity.Transform.State; }
			catch (InvalidOperationException) { return; }
			throw new InvalidOperationException("Worker-thread gameplay access was not rejected.");
		}).GetAwaiter().GetResult();
		if (Input.Action("MissingAction").Strength != 0)
		{
			throw new InvalidOperationException("Unknown native action did not return zero.");
		}
	}

	public override void OnUpdateBegin(float deltaTime)
	{
		if (Time.DeltaTime != deltaTime) { throw new InvalidOperationException("Scene timestep was lost."); }
		Transform.Rotation += 1;
	}

	public override void OnUpdate(float deltaTime) => Transform.Position += new Vector2(deltaTime * 100, 0);
	public override void OnUpdateEnd(float deltaTime) => Transform.Scale += Vector2.One;
	public override void OnDisable() => Transform.Rotation = 10;
	public override void OnEnable() => Transform.Rotation = 20;
	public override void OnDestroy() => Transform.Rotation = 99;
}

public sealed class FaultProbe : Behaviour
{
	public override void OnUpdate(float deltaTime)
	{
		Transform.Position += Vector2.One;
		throw new InvalidOperationException("Intentional script failure");
	}
	public override void OnDestroy() => Transform.Rotation = 99;
}

public sealed class LifetimeVictim : Behaviour
{
	internal static Entity FirstOwner;
	internal static bool Captured;
	public override void OnAwake()
	{
		if (!Captured) { FirstOwner = Entity; Captured = true; }
	}
}

public sealed class LifetimeObserver : Behaviour
{
	public override void OnAwake()
	{
		if (LifetimeVictim.FirstOwner.IsValid)
		{
			throw new InvalidOperationException("A destroyed owner's handle remained valid.");
		}
		try { _ = LifetimeVictim.FirstOwner.Transform.State; }
		catch (InvalidOperationException) { Transform.Rotation = 77; return; }
		throw new InvalidOperationException("A stale handle allowed Transform access.");
	}
}

public sealed class ConstructorFault : Behaviour
{
	public ConstructorFault() => throw new InvalidOperationException("Intentional constructor failure");
}

public sealed class AllocationProbe : Behaviour
{
	private int _updates;
	private long _allocated;
	private InputAction _action;
	public override void OnAwake() => _action = Input.Action("MissingAction");
	public override void OnUpdate(float deltaTime)
	{
		var state = Transform.State;
		state.Position.X += deltaTime + _action.Strength;
		Transform.State = state;
		if (Entity.HasComponent<TextRenderer>()) { throw new InvalidOperationException("Unexpected text trait."); }
		_updates++;
		if (_updates == 100) { _allocated = GC.GetAllocatedBytesForCurrentThread(); }
		if (_updates == 1000 && GC.GetAllocatedBytesForCurrentThread() != _allocated)
		{
			throw new InvalidOperationException("Managed hot path allocated after warmup.");
		}
	}
}

public sealed class BindingsProbe : Behaviour
{
	internal static Scene PreviousScene;
	private Entity _temporary;
	private TextRenderer _text = null!;
	private SpriteRenderer _sprite = null!;
	private int _stage;

	public override void OnAwake()
	{
		PreviousScene = Entity.Scene;
		var caption = PreviousScene.FindEntity("Caption") ?? throw new InvalidOperationException("Missing authored entity.");
		if (PreviousScene.FindEntity("Missing") != null) { throw new InvalidOperationException("Missing entity was found."); }
		_text = caption.GetComponent<TextRenderer>() ?? throw new InvalidOperationException("Missing text binding.");
		caption.Name = "Caption café";
		if (caption.Name != "Caption café") { throw new InvalidOperationException("UTF-8 entity name failed."); }
		_text.Text = "C# café ✓";
		if (_text.Text != "C# café ✓") { throw new InvalidOperationException("UTF-8 native text failed."); }
		caption.IsVisible = false;
		caption.IsEnabled = false;
		if (caption.IsVisible || caption.IsActive) { throw new InvalidOperationException("Native entity state failed."); }
		caption.IsVisible = true;
		caption.IsEnabled = true;
		_sprite = caption.GetComponent<SpriteRenderer>() ?? throw new InvalidOperationException("Missing sprite binding.");
		_sprite.Order = 17;
		_sprite.FlipX = true;
		_sprite.FlipY = true;
		if (_sprite.Order != 17 || !_sprite.FlipX || !_sprite.FlipY) { throw new InvalidOperationException("Sprite state failed."); }
		try { _ = TextureAsset.FromPath("../Outside.png"); throw new Exception("Traversal accepted."); }
		catch (ArgumentException) { }
		try { PreviousScene.Load("Scenes/Main.lnscene"); throw new Exception("Awake scene transition accepted."); }
		catch (InvalidOperationException) { }
		_temporary = PreviousScene.CreateEntity("Temporary");
		_temporary.Transform.Position = new Vector2(10, 20);
		_temporary.Destroy();
		_temporary.Destroy();
	}

	public override void OnUpdate(float deltaTime)
	{
		if (_stage == 0 && !_temporary.IsValid) { throw new InvalidOperationException("Destroy was not deferred."); }
		if (_stage == 1 && _temporary.IsValid) { throw new InvalidOperationException("Destroyed entity token survived."); }
		if (_stage == 2)
		{
			if (_sprite.IsValid) { throw new InvalidOperationException("Removed component view remained valid."); }
			try { _ = _sprite.Order; throw new Exception("Removed trait accepted access."); }
			catch (InvalidOperationException) { }
		}
		_text.IsEnabled = !_text.IsEnabled;
		Transform.Position = new Vector2(++_stage, 0);
	}
}

public sealed class BindingLifetimeObserver : Behaviour
{
	public override void OnAwake()
	{
		if (BindingsProbe.PreviousScene.IsValid) { throw new InvalidOperationException("Cleared scene token survived."); }
		try { BindingsProbe.PreviousScene.FindEntity("Caption"); }
		catch (InvalidOperationException) { Transform.Position = new Vector2(78, 0); return; }
		throw new InvalidOperationException("Cleared scene accepted a lookup.");
	}
}

public sealed class GameplayCompanion : Behaviour
{
	internal bool Awoke;
	public override void OnAwake() => Awoke = true;
}

public sealed class GameplayProbe : Behaviour
{
	private Entity _ground;
	private BoxCollider2D _groundBox = null!;
	private RigidBody2D _body = null!;
	private int _updates, _contacts;
	private long _allocated;
	public override bool UpdatesWhenPaused => true;
	public override void OnAwake()
	{
		const string resourceText = "Resource café ✓\n";
		if (Resources.ReadText("Plain.txt") != resourceText || Resources.ReadText("Sealed.txt") != resourceText
			|| Resources.ReadBytes("Empty.txt").Length != 0) throw new Exception("Plain/sealed resource reading failed.");
		bool windowRejected = false;
		try { _ = Window.Size; } catch (InvalidOperationException) { windowRejected = true; }
		if (!windowRejected || Application.IsEditor) throw new Exception("Headless host contract failed.");
		var scene = Entity.Scene;
		scene.Gravity = new Vector2(0, -1);
		if (scene.Gravity != new Vector2(0, -1)) throw new Exception("Gravity round trip failed.");
		_ground = scene.CreateEntity("Managed Ground"); _ground.Transform.Position = new Vector2(0, -50);
		_ground.AddComponent<RigidBody2D>(body => body.Configure(BodyType.Static));
		_groundBox = _ground.AddComponent<BoxCollider2D>(box => box.Configure(new Vector2(80, 20), friction: 0));
		_body = Entity.AddComponent<RigidBody2D>(body => body.Configure(BodyType.Dynamic, true));
		Entity.AddComponent<BoxCollider2D>(box => box.Configure(new Vector2(10), friction: 0));
		_body.LinearVelocity = new Vector2(0, -120);
		if (_body.BodyType != BodyType.Dynamic || !_body.IsFixedRotation) throw new Exception("Rigid body configuration failed.");
		if (!scene.Raycast(new Vector2(0, 30), new Vector2(0, -200), out var hit, Entity) || hit.Entity != _ground || hit.Normal.Y < 0.9f) throw new Exception("Native raycast failed.");
		var child = scene.CreateEntity("Hierarchy Child"); child.Transform.Position = new Vector2(7, 9); child.SetParent(Entity, false);
		if (Entity.ChildCount != 1 || Entity.GetChild(0) != child || child.Parent != Entity || child.WorldTransform.Position != new Vector2(7, 9)) throw new Exception("Hierarchy round trip failed.");
		var combo = child.AddComponent<ComboBox>(value => value.SetField("Options", "First|Second"));
		combo.SetPrefix("Mode: "); combo.SelectedIndex = 1;
		if (!child.GetComponent<TextRenderer>()!.Text.Contains("Second")) throw new Exception("Dropdown label was not refreshed.");
		child.SetEnabled(false);
		bool initializerRejected = false;
		try { child.AddComponent<AudioPlayer>(_ => throw new ArgumentException("Intentional initializer failure")); }
		catch (ArgumentException) { initializerRejected = true; }
		if (!initializerRejected) throw new Exception("Initializer exception was swallowed.");
		try { Entity.SetParent(child); throw new Exception("Hierarchy cycle accepted."); } catch (InvalidOperationException) { }
		var camera = Entity.AddComponent<Camera2D>(); camera.SetField("Offset", new Vector2(4, 5));
		if (camera.GetField<Vector2>("Offset") != new Vector2(4, 5)) throw new Exception("Vector2 reflection failed.");
		var text = Entity.AddComponent<TextRenderer>(); text.Text = "Reflection café"; text.SetField("Color", new Vector3(0.2f, 0.4f, 0.6f));
		if (text.GetField<string>("Text") != text.Text || text.GetField<Vector3>("Color").Y != 0.4f) throw new Exception("Native reflection failed.");
		text.SetField("Size", 23f); text.SetField("Order", 12); text.SetField("Centered", false);
		if (text.GetField<float>("Size") != 23 || text.GetField<int>("Order") != 12 || text.GetField<bool>("Centered")) throw new Exception("Reflected scalar type mismatch.");
		var button = Entity.AddComponent<Button>(); button.IsSelected = true;
		if (!button.IsSelected) throw new Exception("Button state failed.");
		button.IsEnabled = false;
		var check = Entity.AddComponent<CheckBox>(); check.IsChecked = true;
		if (!check.IsChecked) throw new Exception("Checkbox state failed.");
		check.IsEnabled = false;
		var bar = Entity.AddComponent<ProgressBar>(); bar.SetRange(2, 8); bar.Value = 40;
		if (bar.Value != 8) throw new Exception("Progress range failed.");
		bar.IsEnabled = false;
		var audio = Entity.AddComponent<AudioPlayer>(source => source.PlayOnAwake = false); audio.Volume = 0.4f; audio.Pitch = 1.2f;
		if (audio.IsPlaying || audio.Volume != 0.4f || audio.Pitch != 1.2f) throw new Exception("Audio state failed.");
		Entity.AddComponent<ParticleEmitter>().EmitAt(Vector2.Zero, 4);
		var companion = Entity.AddBehaviour<GameplayCompanion>();
		if (!companion.Awoke || !ReferenceEquals(companion, Entity.GetBehaviour<GameplayCompanion>())) throw new Exception("Dynamic managed behaviour failed.");
		Entity.RemoveBehaviour<GameplayCompanion>();
		Transform.Scale = new Vector2(1, 91);
	}
	public override void OnUpdate(float deltaTime)
	{
		_updates++;
		if (_updates == 2 && Entity.GetBehaviour<GameplayCompanion>() != null) throw new Exception("Managed removal was not deferred safely.");
		if (_updates == 2 && Entity.GetChild(0).HasComponent<AudioPlayer>()) throw new Exception("Failed initializer did not roll back at the safe boundary.");
		if (_updates == 20) _ground.RemoveComponent<BoxCollider2D>();
		if (_updates == 21 && (_groundBox.IsValid || Entity.Scene.RaycastNormal(new Vector2(0, 50), new Vector2(0, -200), out _, Entity))) throw new Exception("Removed native shape remained queryable.");
		// Warm and then verify the native velocity/query path without managed view or text allocation.
		_ = _body.LinearVelocity;
		_ = Entity.Scene.RaycastNormal(new Vector2(1000, 50), new Vector2(0, -200), out _, Entity);
		if (_updates == 100) _allocated = GC.GetAllocatedBytesForCurrentThread();
		if (_updates == 1000 && GC.GetAllocatedBytesForCurrentThread() != _allocated) throw new Exception("Physics hot path allocated.");
		Transform.Scale = new Vector2(_updates, _contacts > 0 ? 92 : 91);
	}
	public override void OnCollision(Entity other)
	{
		if (other == _ground) _contacts++;
	}
}

public sealed class RenderProbe : Behaviour
{
	public override void OnRender() => Transform.Position += Vector2.UnitX;
}

/// <summary>Counts every contact phase it hears; ContactProbe attaches it to the trigger zone.</summary>
public sealed class ContactRecorder : Behaviour
{
	public int Begins, Ends, Enters, Exits;
	public Entity LastVisitor;
	public override void OnCollision(Entity other) => Begins++;
	public override void OnCollisionEnd(Entity other) => Ends++;
	public override void OnTriggerEnter(Entity other) { Enters++; LastVisitor = other; }
	public override void OnTriggerExit(Entity other) { Exits++; LastVisitor = other; }
}

/// <summary>Drops a body through a static trigger onto static ground, then lifts it off again.</summary>
public sealed class ContactProbe : Behaviour
{
	private RigidBody2D _body = null!;
	private ContactRecorder _zone = null!;
	private Entity _ground;
	private int _updates, _begins, _ends, _enters, _exits;
	public override void OnAwake()
	{
		var scene = Entity.Scene;
		scene.Gravity = new Vector2(0, -10);
		_ground = scene.CreateEntity("Contact Ground"); _ground.Transform.Position = new Vector2(0, -50);
		_ground.AddComponent<RigidBody2D>(body => body.Configure(BodyType.Static));
		_ground.AddComponent<BoxCollider2D>(box => box.Configure(new Vector2(200, 20)));
		var zone = scene.CreateEntity("Contact Zone"); zone.Transform.Position = new Vector2(0, 40);
		zone.AddComponent<RigidBody2D>(body => body.Configure(BodyType.Static));
		var sensor = zone.AddComponent<BoxCollider2D>(box => box.Configure(new Vector2(60, 20), trigger: true));
		if (!sensor.IsTrigger) throw new Exception("Trigger configuration did not round trip.");
		_zone = zone.AddBehaviour<ContactRecorder>();
		Transform.Position = new Vector2(0, 100);
		_body = Entity.AddComponent<RigidBody2D>(body => body.Configure(BodyType.Dynamic, true));
		Entity.AddComponent<BoxCollider2D>(box => box.Configure(new Vector2(10)));
	}
	public override void OnUpdate(float deltaTime)
	{
		if (++_updates == 120) _body.SetPosition(new Vector2(0, 300));
		// The trigger hears the visitor; the falling body must never be told about the trigger.
		if (_zone.Begins != 0 || _zone.Ends != 0) throw new Exception("Trigger produced a physical contact.");
		if (_zone.Enters > 0 && _zone.LastVisitor != Entity) throw new Exception("Trigger reported the wrong visitor.");
		// Physics owns position and rotation, so the observed counts travel through Scale.
		Transform.Scale = new Vector2(_zone.Enters + _zone.Exits * 10, _begins + _ends * 10);
	}
	public override void OnCollision(Entity other) { if (other == _ground) _begins++; }
	public override void OnCollisionEnd(Entity other) { if (other == _ground) _ends++; }
	public override void OnTriggerEnter(Entity other) => _enters++;
	public override void OnTriggerExit(Entity other) => _exits++;
	public override void OnDestroy() { if (_enters != 0 || _exits != 0) throw new Exception("A visitor received trigger events."); }
}

/// <summary>Counts contact phases and names the entity each ending reported, read inside the callback.</summary>
public sealed class EndingRecorder : Behaviour
{
	public int Begins, Ends, Enters, Exits;
	public string LastEnded = "";
	public override void OnCollision(Entity other) => Begins++;
	public override void OnCollisionEnd(Entity other) { Ends++; LastEnded = other.Name; }
	public override void OnTriggerEnter(Entity other) => Enters++;
	public override void OnTriggerExit(Entity other) { Exits++; LastEnded = other.Name; }
}

/// <summary>Ends contacts and overlaps by destroying entities and a trigger collider, and overlaps two triggers.</summary>
public sealed class ReleaseProbe : Behaviour
{
	private EndingRecorder _ground = null!, _zone = null!, _removed = null!, _left = null!, _right = null!;
	private Entity _resting, _guest, _removedZone, _rightTrigger;
	private int _updates;

	private Entity Body(string name, Vector2 position, BodyType type, Vector2 size, bool trigger = false)
	{
		var entity = Entity.Scene.CreateEntity(name);
		entity.Transform.Position = position;
		entity.AddComponent<RigidBody2D>(body => body.Configure(type, true));
		entity.AddComponent<BoxCollider2D>(box => box.Configure(size, trigger: trigger));
		return entity;
	}

	public override void OnAwake()
	{
		var scene = Entity.Scene;
		scene.Gravity = new Vector2(0, -10);
		_ground = Body("Release Ground", new Vector2(0, -50), BodyType.Static, new Vector2(200, 20)).AddBehaviour<EndingRecorder>();
		_resting = Body("Resting", new Vector2(0, -35), BodyType.Dynamic, new Vector2(10));
		_zone = Body("Release Zone", new Vector2(300, 0), BodyType.Static, new Vector2(60), true).AddBehaviour<EndingRecorder>();
		_guest = Body("Guest", new Vector2(300, 0), BodyType.Kinematic, new Vector2(10));
		_removedZone = Body("Removed Zone", new Vector2(600, 0), BodyType.Static, new Vector2(60), true);
		_removed = _removedZone.AddBehaviour<EndingRecorder>();
		Body("Lingering Guest", new Vector2(600, 0), BodyType.Kinematic, new Vector2(10));
		_left = Body("Left Trigger", new Vector2(900, 0), BodyType.Kinematic, new Vector2(20), true).AddBehaviour<EndingRecorder>();
		_rightTrigger = Body("Right Trigger", new Vector2(905, 0), BodyType.Kinematic, new Vector2(20), true);
		_right = _rightTrigger.AddBehaviour<EndingRecorder>();
	}

	private static void Expect(bool condition, string message)
	{
		if (!condition) throw new Exception(message);
	}

	public override void OnUpdate(float deltaTime)
	{
		_updates++;
		if (_updates == 30)
		{
			Expect(_ground.Begins == 1 && _ground.Ends == 0, $"Resting contact did not begin once ({_ground.Begins}/{_ground.Ends}).");
			Expect(_zone.Enters == 1 && _removed.Enters == 1, "A trigger did not hear its guest enter.");
			Expect(_left.Enters == 1 && _right.Enters == 1, $"Overlapping triggers did not detect each other ({_left.Enters}/{_right.Enters}).");
			_resting.Destroy();
			_guest.Destroy();
			_rightTrigger.Destroy();
			_removedZone.RemoveComponent<BoxCollider2D>();
		}
		else if (_updates >= 31)
		{
			Expect(_ground.Ends == 1 && _ground.LastEnded == "Resting", $"Destroyed body's contact ended {_ground.Ends} times, naming '{_ground.LastEnded}'.");
			Expect(_zone.Exits == 1 && _zone.LastEnded == "Guest", $"Destroyed guest left its trigger {_zone.Exits} times, naming '{_zone.LastEnded}'.");
			Expect(_removed.Exits == 1 && _removed.LastEnded == "Lingering Guest", $"Removed trigger collider ended {_removed.Exits} overlaps.");
			Expect(_left.Exits == 1 && _left.LastEnded == "Right Trigger", $"Destroyed trigger left the other {_left.Exits} times.");
			Expect(_right.Exits == 0, "A destroyed trigger heard its own ending.");
			Transform.Scale = new Vector2(_updates);
		}
	}
}

/// <summary>Checks impulse and per-step force against the body's derived mass without gravity.</summary>
public sealed class ForceProbe : Behaviour
{
	private RigidBody2D _body = null!;
	private int _updates;
	public override void OnAwake()
	{
		var scene = Entity.Scene;
		scene.Gravity = Vector2.Zero;
		_body = Entity.AddComponent<RigidBody2D>(body => body.Configure(BodyType.Dynamic, true));
		Entity.AddComponent<BoxCollider2D>(box => box.Configure(new Vector2(20), density: 2));
		// 20 px = 0.2 m, so a 0.04 m^2 box at density 2 weighs 0.08 kg.
		if (MathF.Abs(_body.Mass - 0.08f) > 0.001f) throw new Exception($"Unexpected body mass {_body.Mass}.");
		_body.ApplyImpulse(new Vector2(_body.Mass * 50, 0));
		if (MathF.Abs(_body.LinearVelocity.X - 50) > 0.01f) throw new Exception("Impulse did not change velocity immediately.");
		var wall = scene.CreateEntity("Force Static");
		var fixedBody = wall.AddComponent<RigidBody2D>(body => body.Configure(BodyType.Static));
		fixedBody.ApplyImpulse(new Vector2(1000, 0));
		if (fixedBody.Mass != 0 || fixedBody.LinearVelocity != Vector2.Zero) throw new Exception("A static body responded to an impulse.");
	}
	public override void OnUpdate(float deltaTime)
	{
		// Sixty steps of 600 px/s^2 add 600 px/s upward.
		if (++_updates <= 60) _body.ApplyForce(new Vector2(0, _body.Mass * 600));
		Transform.Scale = _body.LinearVelocity;
	}
}

/// <summary>Queries static boxes and a trigger with box and circle overlaps, then checks allocation.</summary>
public sealed class OverlapProbe : Behaviour
{
	public override void OnAwake()
	{
		var scene = Entity.Scene;
		Entity Place(string name, float x, bool trigger = false)
		{
			var entity = scene.CreateEntity(name); entity.Transform.Position = new Vector2(x, 0);
			entity.AddComponent<RigidBody2D>(body => body.Configure(BodyType.Static));
			entity.AddComponent<BoxCollider2D>(box => box.Configure(new Vector2(20), trigger: trigger));
			return entity;
		}
		var left = Place("Overlap Left", 0);
		var right = Place("Overlap Right", 50, trigger: true);
		var far = Place("Overlap Far", 200);
		var found = new Entity[4];
		if (scene.OverlapBox(new Vector2(25, 0), new Vector2(80, 20), found) != 2
			|| !found.AsSpan(0, 2).Contains(left) || !found.AsSpan(0, 2).Contains(right)) throw new Exception("Box overlap missed an entity or a trigger.");
		if (scene.OverlapBox(new Vector2(25, 0), new Vector2(80, 20), found, left) != 1 || found[0] != right) throw new Exception("Overlap ignored entity was reported.");
		if (scene.OverlapCircle(new Vector2(200, 14), 5, found) != 1 || found[0] != far) throw new Exception("Circle overlap failed.");
		if (scene.OverlapCircle(new Vector2(200, 40), 5, found) != 0) throw new Exception("Disjoint circle reported an overlap.");
		var single = new Entity[1];
		if (scene.OverlapBox(new Vector2(25, 0), new Vector2(80, 20), single) != 2 || single[0] == default) throw new Exception("A short result buffer lost the total count.");
		far.SetEnabled(false);
		if (scene.OverlapCircle(new Vector2(200, 0), 5, found) != 0) throw new Exception("A disabled entity was reported.");
		for (int index = 0; index < 10; index++) scene.OverlapBox(new Vector2(25, 0), new Vector2(80, 20), []);
		long allocated = GC.GetAllocatedBytesForCurrentThread();
		for (int index = 0; index < 100; index++)
		{
			if (scene.OverlapBox(new Vector2(25, 0), new Vector2(80, 20), []) != 2) throw new Exception("Count-only overlap failed.");
		}
		if (GC.GetAllocatedBytesForCurrentThread() != allocated) throw new Exception("Count-only overlap queries allocated.");
		Transform.Scale = new Vector2(7);
	}
}

/// <summary>Separates colliders by layer, filters queries by layer, and sweeps rotated boxes and circles.</summary>
public sealed class LayerProbe : Behaviour
{
	private Entity _ghost, _solid;
	private int _updates;

	private static void Expect(bool condition, string message)
	{
		if (!condition) throw new Exception(message);
	}

	private Entity Place(string name, Vector2 position, BodyType type, Vector2 size, int layer, uint collidesWith = Scene.AllLayers)
	{
		var entity = Entity.Scene.CreateEntity(name);
		entity.Transform.Position = position;
		entity.AddComponent<RigidBody2D>(body => body.Configure(type, true));
		var box = entity.AddComponent<BoxCollider2D>(box => box.Configure(size));
		box.Layer = layer;
		box.CollidesWith = collidesWith;
		return entity;
	}

	public override void OnAwake()
	{
		var scene = Entity.Scene;
		scene.Gravity = new Vector2(0, -10);
		Place("Layer Ground", new Vector2(0, -50), BodyType.Static, new Vector2(400, 20), 0);
		_ghost = Place("Ghost", new Vector2(-50, 0), BodyType.Dynamic, new Vector2(10), 1, ~1u);
		_solid = Place("Solid", new Vector2(50, 0), BodyType.Dynamic, new Vector2(10), 0);
		// Query-only geometry must still appear in overlaps, rays and shape sweeps.
		var markerA = Place("Marker A", new Vector2(300, 0), BodyType.Static, new Vector2(10), 2, collidesWith: 0);
		var grid = new GridPathfinder(3, 2);
		bool[] walkable = [true, false, true, true, true, true];
		Expect(grid.NextStep(walkable, 0, 2) == 3, "Grid search did not route around the wall.");
		walkable[4] = false;
		Expect(grid.NextStep(walkable, 0, 2) == -1 && grid.NextStep(walkable, 0, 0) == 0,
			"Grid search reused stale state after a terrain edit.");
		var slope = new OneWaySurface(new(0, 0), new(10, 5));
		Expect(slope.TryLand(new(5, 8), new(5, -2), out var landing, out var fraction) && landing == new Vector2(5, 2.5f)
			&& MathF.Abs(fraction - 0.55f) < 0.001f, "A descending sweep missed the slope.");
		Expect(!slope.TryLand(new(5, -2), new(5, 8), out _, out _) && !slope.TryLand(new(20, 8), new(20, -2), out _, out _),
			"A one-way landing accepted upward movement or crossed an endpoint.");
		var flat = new OneWaySurface(new(-620, -209), new(516, -209));
		var foot = new Vector2(-404, -209);
		for (int i = 0; i < 180; i++)
		{
			var next = foot + new Vector2(4.5f, -0.3f);
			Expect(flat.TryLand(foot, next, out var contact, out _) && contact.Y == -209,
				"Repeated standing sweeps drifted through a horizontal platform.");
			foot = new(next.X, contact.Y);
		}
		var markerB = Place("Marker B", new Vector2(330, 0), BodyType.Static, new Vector2(10), 3);
		var markerC = Place("Marker C", new Vector2(400, 50), BodyType.Static, new Vector2(10), 4);
		bool[] tiles = [true, true, false, true, true, true];
		var merged = SolidTilemap.Merge(tiles, 3, 2);
		Expect(merged.SequenceEqual(new SolidTilemap.Region[] { new(0, 0, 2, 2), new(2, 1, 1, 1) }),
			"Merging solid terrain did not preserve the empty tile.");
		var tileBoxes = SolidTilemap.CreateColliders(scene, tiles, 3, 2, new(500, 0), new(10), 6, 0);
		Expect(tileBoxes.Length == 2 && scene.Raycast(new(505, 40), new(0, -50), out var ground, layers: 1u << 6)
			&& ground.Entity == tileBoxes[0] && MathF.Abs(ground.Position.Y - 20) < 1, "A merged native collider missed its roof.");
		var layer = new ParallaxLayer(new(10, 20), new(0.25f, 0.5f));
		Expect(layer.Position(new(100, 40)) == new Vector2(85, 40)
			&& layer.RepeatX(new(-100, 40), 50) == new Vector2(-115, 40), "Parallax projection or backward wrap failed.");
		var looping = new SpriteAnimationClip(2, 2, 1, 3, 0.125f, new(28));
		var once = new SpriteAnimationClip(2, 2, 1, 3, 0.125f, new(28), false);
		Expect(looping.Region(1) == (new Vector2(0, 0.5f), new Vector2(0.5f, 1))
			&& looping.FrameAt(0.5) == 1 && once.FrameAt(6) == 2, "Sprite atlas indexing or playback bounds failed.");
		var states = new AnimationStates<DayOfWeek>(DayOfWeek.Monday, new Dictionary<DayOfWeek, AnimationStates<DayOfWeek>.State>
		{
			[DayOfWeek.Monday] = new(looping), [DayOfWeek.Tuesday] = new(once, 0.25f)
		});
		Expect(states.Select(DayOfWeek.Tuesday) && !states.Select(DayOfWeek.Monday), "An animation action was interrupted early.");
		states.Advance(0.25f);
		Expect(states.Select(DayOfWeek.Monday) && states.Elapsed == 0 && states.Clip == looping, "Animation state did not unlock and reset.");
		var mask = new PixelMask(5, 4);
		Expect(mask.Fill(-2, 0, 6, 2, true) == 8 && mask.Disk(2, 1, 1, false) == 4
			&& mask.IsSolid(3, 0) && !mask.IsSolid(2, 0) && !mask.IsSolid(-1, 0), "Clipped pixel edits did not preserve the terrain boundary.");
		var flow = new GridFlowField(3, 2);
		walkable[4] = true;
		Expect(flow.Build(walkable, 2) && flow.Next(0) == 3 && flow.Next(5) == 2
			&& flow.Next(2) == 2 && flow.Next(1) == -1, "The shared flow did not route around the blocked cell.");
		Expect(!flow.Build(walkable, 1) && flow.Next(0) == -1, "A rejected flow goal exposed stale directions.");
		int releasedChunks = 0;
		var chunks = new ChunkWindow<object>(coordinate => coordinate.X >= 3 ? throw new IOException("Test load failure") : new(), _ => releasedChunks++);
		Expect(ChunkCoordinate.FromCell(-1, -17, 16) == new ChunkCoordinate(-1, -2), "Signed chunk division rounded toward zero.");
		Expect(chunks.Move(new(0, 0), 1) && chunks.Count == 9 && !chunks.Move(new(0, 0), 1), "A stationary window reloaded chunks.");
		var center = chunks.Find(new(0, 0));
		Expect(chunks.Move(new(1, 0), 1) && chunks.Count == 9 && chunks.Find(new(0, 0)) == center && releasedChunks == 3,
			"Shifting the window did not retain the overlap.");
		try { chunks.Move(new(2, 1), 1); Expect(false, "The chunk load should have failed."); }
		catch (IOException) { }
		Expect(chunks.Count == 9 && chunks.Find(new(0, 0)) == center, "A failed chunk load replaced the active window.");
		chunks.Clear();
		Expect(chunks.Count == 0 && chunks.Find(new(0, 0)) is null, "Clearing the window left a chunk resident.");
		tileBoxes[0].Destroy();
		tileBoxes[1].Destroy();

		var ghostBox = _ghost.GetComponent<BoxCollider2D>()!;
		Expect(ghostBox.Layer == 1 && ghostBox.CollidesWith == ~1u, "Collider layers did not round trip.");
		Expect(_solid.GetComponent<BoxCollider2D>()!.CollidesWith == Scene.AllLayers, "A collider did not default to every layer.");
		try { ghostBox.Layer = 32; Expect(false, "An out-of-range layer was accepted."); }
		catch (ArgumentOutOfRangeException) { }

		var found = new Entity[4];
		Expect(scene.OverlapBox(new Vector2(315, 0), new Vector2(60, 20), found) == 2, "An unfiltered overlap missed a layer.");
		Expect(scene.OverlapBox(new Vector2(315, 0), new Vector2(60, 20), found, layers: 1u << 2) == 1 && found[0] == markerA, "Layer 2 overlap failed.");
		Expect(scene.OverlapBox(new Vector2(315, 0), new Vector2(60, 20), found, layers: 1u << 3) == 1 && found[0] == markerB, "Layer 3 overlap failed.");
		Expect(scene.OverlapBox(new Vector2(400, 0), new Vector2(100, 4), found, layers: 1u << 4) == 0, "An axis-aligned box reached a marker above it.");
		Expect(scene.OverlapBox(new Vector2(400, 0), new Vector2(100, 4), 90, found, layers: 1u << 4) == 1 && found[0] == markerC, "A rotated overlap box missed.");

		Expect(!scene.Raycast(new Vector2(300, 100), new Vector2(0, -200), out _, layers: 1u << 3), "A ray hit a filtered layer.");
		Expect(scene.Raycast(new Vector2(300, 100), new Vector2(0, -200), out var ray, layers: 1u << 2)
			&& ray.Entity == markerA && MathF.Abs(ray.Position.Y - 5) < 1, $"Layered ray missed ({ray.Position}).");

		Expect(scene.CastCircle(new Vector2(330, 100), 5, new Vector2(0, -200), out var circle, layers: 1u << 3)
			&& circle.Entity == markerB && MathF.Abs(circle.Fraction - 0.45f) < 0.01f && MathF.Abs(circle.Position.Y - 5) < 1,
			$"Circle cast hit {circle.Entity.IsValid} at {circle.Position}, fraction {circle.Fraction}.");
		Expect(!scene.CastCircle(new Vector2(330, 100), 5, new Vector2(0, -200), out _, layers: 1u << 5), "A cast hit a filtered layer.");
		// A box turned 45 degrees leads with a corner 7.07 px below its center.
		Expect(scene.CastBox(new Vector2(300, 100), new Vector2(10), 45, new Vector2(0, -200), out var box, layers: 1u << 2)
			&& box.Entity == markerA && MathF.Abs(box.Fraction - 0.4396f) < 0.01f, $"Rotated box cast fraction {box.Fraction}.");
		Expect(scene.CastBox(new Vector2(300, 100), new Vector2(10), 0, new Vector2(0, -200), out box, layers: 1u << 2)
			&& MathF.Abs(box.Fraction - 0.45f) < 0.01f, $"Box cast fraction {box.Fraction}.");
	}

	public override void OnUpdate(float deltaTime)
	{
		if (++_updates < 90) return;
		// The ghost's mask leaves out the ground's layer, so it falls through while the solid box lands.
		Expect(_ghost.Transform.Position.Y < -100, $"A masked-out collider still collided ({_ghost.Transform.Position.Y}).");
		Expect(_solid.Transform.Position.Y > -45, $"A collider fell through a layer it collides with ({_solid.Transform.Position.Y}).");
		Transform.Scale = new Vector2(9);
	}
}

/// <summary>Edits, persists, restores and resets the native action map without a window.</summary>
public sealed class InputBindingProbe : Behaviour
{
	public override void OnAwake()
	{
		var jump = Input.Action("Probe Jump");
		if (jump.BindingCount != 0) throw new Exception("An unmapped action reported bindings.");
		var space = new InputBinding(InputDevice.Keyboard, 32);
		var pad = new InputBinding(InputDevice.GamepadAxis, 1, -1, 0);
		jump.SetBindings([space, pad], 0.3f);
		if (jump.BindingCount != 2 || MathF.Abs(jump.Deadzone - 0.3f) > 1e-6f || jump.GetBinding(0) != space || jump.GetBinding(1) != pad)
			throw new Exception("Bindings did not round trip.");
		string saved = Input.SaveBindings();
		if (!saved.Contains("Probe Jump")) throw new Exception("Saved bindings omitted the action.");
		jump.SetBindings([]);
		if (jump.BindingCount != 0 || MathF.Abs(jump.Deadzone - 0.3f) > 1e-6f) throw new Exception("Unbinding failed or lost the deadzone.");
		Input.LoadBindings(saved);
		if (jump.BindingCount != 2 || jump.GetBinding(1) != pad) throw new Exception("Loading saved bindings failed.");
		Expect<InvalidOperationException>(() => Input.LoadBindings("not an action map"));
		Expect<InvalidOperationException>(() => jump.SetBindings([space, new InputBinding(InputDevice.GamepadButton, 99)]));
		if (jump.BindingCount != 2) throw new Exception("A rejected change modified the map.");
		Expect<InvalidOperationException>(() => Input.TryGetPressedBinding(out _));
		Input.ResetBindings();
		var fire = Input.Action("Probe Fire");
		if (jump.BindingCount != 0 || fire.BindingCount != 1 || fire.GetBinding(0) != new InputBinding(InputDevice.MouseButton, 0))
			throw new Exception("Reset did not restore the authored map.");
		Input.LoadBindings("""{"actions":[]}""");
		Transform.Scale = new Vector2(5);
	}

	private static void Expect<T>(Action action) where T : Exception
	{
		try { action(); }
		catch (T) { return; }
		throw new Exception($"Expected {typeof(T).Name}.");
	}
}

public enum ProbeMode { Slow, Fast, Reverse }

/// <summary>An editable enum saved by name; Awake reports the chosen option through Scale.</summary>
public sealed class ChoiceProbe : Behaviour
{
	[Editable] public ProbeMode Mode = ProbeMode.Fast;
	public override void OnAwake() => Transform.Scale = new Vector2((int)Mode + 1);
}

/// <summary>Counts its wakes and updates into Scale, to prove a reload around it neither re-woke nor stopped it.</summary>
public sealed class AwakeCounter : Behaviour
{
	private int _awakes, _updates;
	public override void OnAwake() => _awakes++;
	public override void OnUpdate(float deltaTime) => Transform.Scale = new Vector2(_awakes, ++_updates);
}

/// <summary>A Behaviour another script can link to from the editor.</summary>
public sealed class LinkTarget : Behaviour { }

/// <summary>Editable links and lists set in authoring; Awake reports which arrived, as Scale bits (127 for all).</summary>
public sealed class LinkProbe : Behaviour
{
	[Editable] public Entity Target;
	[Editable] public LinkTarget? Helper;
	[Editable] public SpriteRenderer? Sprite;
	[Editable] public List<int> Numbers = [1, 2];
	[Editable] public Vector2[] Points = [];
	[Editable] public List<Entity> Group = [];
	[Editable] public List<ProbeMode> Modes = [];

	public override void OnAwake()
	{
		int arrived = (Target.IsValid && Target.Name == "Link Target" ? 1 : 0)
			| (Helper != null && Helper.Entity.Name == "Link Helper" ? 2 : 0)
			| (Sprite != null && Sprite.Entity == Target ? 4 : 0)
			| (Numbers.SequenceEqual([5, 6, 7]) ? 8 : 0)
			| (Points.Length == 1 && Points[0] == new Vector2(1, 2) ? 16 : 0)
			| (Group.Count == 2 && Group[0] == Target && Helper != null && Group[1] == Helper.Entity ? 32 : 0)
			| (Modes.SequenceEqual([ProbeMode.Reverse, ProbeMode.Fast]) ? 64 : 0);
		Transform.Scale = new Vector2(arrived);
	}
}

/// <summary>Proves the previous session's collectible game contexts were reclaimed after shutdown.</summary>
public sealed class ReclamationProbe : Behaviour
{
	public override void OnAwake()
	{
		// Verification-only access to the SDK's private bookkeeping; games have no reason to call this.
		const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
		var runtime = typeof(Behaviour).Assembly.GetType("Lion.Engine.Internal.ScriptRuntime", true)!;
		int alive = (int)runtime.GetMethod("CountLiveUnloadedContexts", flags)!.Invoke(null, [10])!;
		int total = (int)runtime.GetProperty("UnloadedContextTotal", flags)!.GetValue(null)!;
		Transform.Scale = new Vector2(alive, total);
	}
}

public sealed class HotReloadPartner : Behaviour
{
	public int Marker;
	public override void OnAwake() => Marker = 42;
}

/// <summary>Accumulates state that an in-place reload must carry; Scale reports updates and carried checks.</summary>
public sealed class HotReloadProbe : Behaviour
{
	private struct Tally { public int Count; public string Label; }
	private sealed class Item { public string Name = ""; public int Count; }
	private sealed class Inventory { public List<Item> Items = []; public Inventory? Self; }

	private static int s_highScore;
	private static HotReloadProbe? s_instance;

	private int _updates, _awakes, _calls;
	private Entity _partner;
	private HotReloadPartner _friend = null!;
	private ProbeMode _mode = ProbeMode.Slow;
	private Tally _tally;
	private List<int> _history = [];
	private Action? _callback;
	private Inventory _inventory = new();
	private Dictionary<string, Item> _byName = [];
	private Item[] _slots = [];

	public override void OnAwake()
	{
		_awakes++;
		_partner = Entity.Scene.CreateEntity("Reload Partner");
		_friend = _partner.AddBehaviour<HotReloadPartner>();
		_mode = ProbeMode.Reverse;
		_tally = new Tally { Count = 5, Label = "kept" };
		_callback = () => _calls++;
		var key = new Item { Name = "Key", Count = 1 };
		_inventory.Items.Add(key);
		_inventory.Items.Add(new Item { Name = "Coin", Count = 9 });
		_inventory.Self = _inventory;
		_byName["Key"] = key;
		_slots = [key, null!];
		s_highScore = 99;
		s_instance = this;
	}

	public override void OnUpdate(float deltaTime)
	{
		_updates++;
		_history.Add(_updates);
		_callback?.Invoke();
		// Carried objects must be the new build's types, or they would keep the retired build alive.
		bool rebuilt = _inventory.GetType().Assembly == GetType().Assembly && _inventory.Items[0].GetType().Assembly == GetType().Assembly;
		int carried = (_awakes == 1 ? 1 : 0) | (_friend.Marker == 42 ? 2 : 0) | (_mode == ProbeMode.Reverse ? 4 : 0)
			| (_tally.Count == 5 && _tally.Label == "kept" ? 8 : 0) | (_history.Count == _updates ? 16 : 0)
			| (_partner.IsValid && ReferenceEquals(_friend, _partner.GetBehaviour<HotReloadPartner>()) ? 32 : 0)
			| (_calls == _updates ? 64 : 0)
			| (rebuilt && _inventory.Items.Count == 2 && _inventory.Items[1].Name == "Coin" && _inventory.Items[1].Count == 9
				&& ReferenceEquals(_inventory.Self, _inventory) ? 128 : 0)
			| (ReferenceEquals(_byName["Key"], _inventory.Items[0]) ? 256 : 0)
			| (_slots.Length == 2 && ReferenceEquals(_slots[0], _inventory.Items[0]) && _slots[1] == null ? 512 : 0)
			| (s_highScore == 99 && ReferenceEquals(s_instance, this) ? 1024 : 0);
		Transform.Scale = new Vector2(_updates, carried);
	}
}
