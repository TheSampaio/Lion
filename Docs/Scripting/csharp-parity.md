# Native gameplay coverage — 0.55.0

The C# SDK forwards gameplay to Lion's existing native owners. It is not a second engine and does
not expose raw Box2D IDs, GPU buffers or DLL pointers. This is gameplay coverage, not literal parity
with every public C++ header. The following surface is implemented; do not invent missing methods.

| Native owner | C# gameplay surface |
| --- | --- |
| Scene / SceneManager | Find/Create/GetEntity, entity count, native trait queries, deferred Load, pause, gravity, Assembly Instantiate |
| Entity / Transform | Lifetime validation, name/enabled/visible/active, hierarchy, world/local transform, scene order, deferred Destroy |
| Component registry | Add/Get/Has/Remove native traits; Add/Get/Remove registered Behaviours; configure-before-Awake |
| RigidBody2D | Body type/fixed-rotation initial configuration, velocity, teleport, center force/impulse and derived mass |
| BoxCollider2D / CircleCollider2D | Dimensions, density/friction/restitution, trigger flag, collision layer (0-31) and collides-with mask applied live, configure/refresh, shape destruction on removal |
| PhysicsWorld | Closest-hit pixel-space raycast, rotated box and circle shape casts, optional ignored owner and layer mask on every query; allocation-free normal-only query; rotated box/circle overlap into a caller span, allocation-free when only counting; native contact-begin/end and trigger enter/exit callbacks |
| SpriteRenderer / Sprite | Resource texture, draw order, flips, normalized UV region, pixel display size, RGB modulation |
| TextRenderer | UTF-8 text, copy style, native bitmap-font/configuration fields |
| Camera2D | Zoom, resolved view, offset, limits and smoothing through shared reflection |
| AudioPlayer / Audio | Source path/loop/volume/pitch/bus/play/stop/state; scene mixer voices and bus volume |
| ParticleComponent | ParticleEmitter burst/position; shared reflected texture, lifetime, motion, size and color configuration |
| PostProcessingComponent | PostProcessing fade plus native reflected finishing-effect fields |
| Button / CheckBox / ComboBox / ProgressBar / WidgetAnchor | Native click/hover/selection/value states, operations, style/configuration and screen anchoring |
| Input | Cached named action strengths/press edges, runtime binding edits, press capture for rebinding, map save/load/reset, pointer, raw key/mouse/gamepad values, last input family |
| Asset / Filesystem / Vault | TextureAsset identity, source/font/particle asset fields, plain/sealed resource reads, project override and executable fallback |
| Window / Application / Clock / Log | Standalone host settings, editor identity, quit, callback timestep, native verbosity-aware logging |

All fourteen native component views use the same Reflect schema as the Inspector. SetField/GetField
support float, int, bool, string, Vector2 and Vector3; asset fields reject absolute/traversal paths.
Field access allocates and is intended for setup. Runtime setters with side effects (texture/clip
replacement, UI state, motion and UVs) have explicit methods/properties. Sprite region/color remain
runtime sprite state, like their native C++ operations, rather than additional serialized scene fields.

## Composition example

```csharp
var actor = Entity.Scene.CreateEntity("Courier");
actor.Transform.Position = new Vector2(192, 155);
actor.AddComponent<RigidBody2D>(body => body.Configure(BodyType.Dynamic, true));
actor.AddComponent<BoxCollider2D>(box => box.Configure(new Vector2(54, 78), friction: 0));
actor.AddBehaviour<Courier>();
```

Cache component views and action values in Awake. Use Transform.State for grouped transform edits,
LinearVelocity for physical movement and RaycastNormal for a per-frame grounded check. SetPosition
teleports the physics body; changing Transform alone does not replace simulation ownership.

## Explicit boundaries

- Editor fields on managed scripts support float/int/bool/string/Vector2, non-flags enums, links to an
  Entity, Behaviour or native component, and arrays/lists of those. Links saved outside their scene or
  Assembly are dropped, and asset references stay strings. Runtime C# may use normal .NET data structures.
- Named action maps are authored in Mane/assets. At runtime, InputAction.SetBindings replaces one
  action's bindings, Input.TryGetPressedBinding captures the next press for a rebinding screen, and
  SaveBindings/LoadBindings exchange the whole map as JSON the game persists itself; ResetBindings
  restores the authored map. Raw key tap follows native release semantics; WasPressed is a press edge.
- Contact-begin/end and trigger enter/exit are available. Only a trigger's owner hears its events and
  two triggers hear each other. Destroying a collider, body or entity ends its contacts and overlaps for
  the survivors; the departing entity is still readable in that callback and hears nothing itself.
  Forces act on the next physics step only; apply continuous thrust every update. Two colliders touch
  only when each one's layer is in the other's mask; queries filter on the collider's layer alone.
- Explicit mixer voices are process-level and must be stopped. Prefer scene-owned AudioPlayer for
  music that must end on a scene transition. File persistence uses .NET in the user's data directory.
- Core rendering backend objects, native entry-point/layer ownership, editor documents and OS shell
  services are engine/tool responsibilities, not unsafe handles exposed to client scripts.
- Compile during Play reloads in place, keeping the scene, physics and carryable C# script fields,
  game objects, collections, delegates and mutable static state; removed or renamed fields start over
  with a warning. Native game-module components are recreated with their reflected fields and woken
  again; their other state starts over. Unloaded game contexts
  are verified to be collected. All Lion operations require the engine thread.

Aster Circuit is the executable proof of the covered path. A commercial release still needs human
playtesting, accessibility/controller QA, art/audio refinement and clean-machine distribution checks.
