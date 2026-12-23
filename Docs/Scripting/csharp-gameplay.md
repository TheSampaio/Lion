# Build a complete C# game

Open `Scripting/Examples/StarCollector` in Mane, Compile, then Play. The project contains only C#
gameplay and scene-authored native traits: menu, movement, pickups, countdown, HUD, victory/defeat,
restart and quit. Enter/Space starts or retries, arrows/WASD move, and Escape quits or stops Play.
The existing Brickout Sandbox remains native and is not migrated.

For a larger gameplay proof, open [Aster Circuit](../../Scripting/Examples/AsterCircuit/README.md).
It is an original action platformer with three themed stages, bosses, weapon unlocks, checkpoints,
local progress, native physics, UI, particles and original synthesized music. All client gameplay
is C#. The [coverage reference](csharp-parity.md) distinguishes supported gameplay from core internals.

Automatic managed startup belongs to the supplied scene player. A developer-owned native entry
point retains ownership of hosting, scene cleanup and shutdown; it must initialize CSharpRuntime
explicitly if it also uses C# gameplay. Packaging managed files alone does not change a custom loop.

## Authoring to distribution

1. Create a project and author entities with Camera 2D, Sprite Renderer and Text Renderer in Mane.
2. Create a C# Behaviour through Add Component / New Component. Compile and attach its full type
   name. Use `[Editable]` fields for float, int, bool, string, Vector2, enum and entity/component-link
   configuration, alone or as arrays and lists.
3. Define actions in the native input map. Resolve entities, traits and InputAction values in OnAwake;
   update their state in the three native update callbacks. Do not access Entity in constructors.
4. Save the entry scene and project. Compile builds scripts against the packaged `Lion.Engine.dll`.
   C#-only projects use a precompiled scene-player module; no C++ source/compiler is needed.
5. Play uses the authored scene; Stop restores its pre-Play snapshot. Compile while editing reconstructs
   the scene with the new script catalog. Compile during Play swaps the scripts in place: the scene and
   physics keep running, OnAwake is not called again, and scripts keep their carried field values (see
   the [architecture notes](csharp-architecture.md) for which fields carry).
6. Export Windows. Mane builds Shipping scripts, seals packaged assets and includes the SDK API,
   scripts, app-local .NET 10 runtime and required licenses. Run the exported executable from any
   working directory. Neither the .NET SDK nor a system .NET installation is needed by the player;
   existing Windows x64 / Visual C++ native runtime prerequisites still apply.

For automation, use `Lion.exe --compile-project <project>` and
`Lion.exe --export-windows <project> <destination>`, waiting for exit and checking the exit code.
All generated files and local export verification artifacts belong under `Build/`, which Git ignores.

## Implemented runtime contracts

| Operation | Ownership and timing |
| --- | --- |
| `Entity.Scene`, `Scene.FindEntity(name)` | Native scene, exact case-sensitive first match. Cache references outside update loops. All authored entities are attached before any Awake runs. |
| `Scene.CreateEntity(name)` | Native-owned bare entity; compose it with AddComponent/AddBehaviour. |
| `Entity.Destroy()` | Idempotent deferred subtree removal. The reference stays valid until the native scene completes removal. |
| `Entity.Name`, `IsEnabled`, `IsVisible`, `IsActive` | Native state; hidden entities still update. IsActive follows enabled ancestry. |
| `HasComponent<T>()`, `GetComponent<T>()` | Fourteen native views; existence checks allocate no wrappers. Cache GetComponent views. Managed scripts use GetBehaviour<T>. |
| `AddComponent<T>(initializer)`, `RemoveComponent<T>()` | Configure before Awake; removal completes after physics. Adding the same native trait twice is rejected. |
| `AddBehaviour<T>()`, `GetBehaviour<T>()`, `RemoveBehaviour<T>()` | Registered managed scripts remain native component adapters; dynamic addition runs Awake immediately. |
| `Parent`, `GetChild`, `SetParent`, `WorldTransform` | Native hierarchy, validated same-scene parenting and cycle rejection. |
| `Scene.Instantiate(path)` | Native Assembly reconstruction; complete hierarchy attaches before Awake. |
| `RigidBody2D`, colliders, `Scene.Raycast`/`CastBox`/`CastCircle`/`OverlapBox`/`OverlapCircle` | Native simulation and pixel-space queries. Queries filter on `Collider2D.Layer`, including query-only colliders with `CollidesWith = 0`. Velocity and ground-normal reads allocate no managed views. |
| `AudioPlayer`, `Scene.Audio` | Native source playback, voice IDs, mixer buses. Stop explicit mixer voices; scene-owned sources clean up automatically. |
| `Button`, `CheckBox`, `ComboBox`, `ProgressBar`, `WidgetAnchor` | Native widget state and reflected style/configuration. |
| `Camera2D`, `PostProcessing`, `ParticleEmitter` | Native framing/effects/emission, not managed replacements. |
| `SpriteRenderer.Texture`, `Order`, `FlipX`, `FlipY` | Forward to the current native trait. TextureAsset is a resource-relative identity; changing textures can perform asset loading. |
| `TextRenderer.Text`, component `IsEnabled` | Native bitmap text/trait state. String reads and changes allocate/encode; avoid rewriting an unchanged HUD every frame. |
| `Scene.Load(path)` | Active-scene update/contact callbacks only. Resource-relative forward-slash path; deferred through SceneManager. |
| `Application.RequestQuit()` | Closes the standalone game or requests Mane to Stop Play. |
| `Resources.ReadText/ReadBytes` | Authored override/executable fallback, native Vault unsealing, maximum 64 MiB decoded. Loading path, not per-frame. |
| `Window` | Standalone title, dimensions, icon, clear color and state. Mutations are rejected in Mane Play. |

All engine access is main-thread-only. Default/stale Entity or Scene values are invalid; guarded
operations throw InvalidOperationException. Clear and scene transitions invalidate old scene and
entity tokens, even when a native caller retains the objects. Component views store no raw pointer:
removal invalidates a view, and replacing the same trait on its living owner retargets that view.
Saved data never contains runtime tokens or machine-specific asset paths.

The SDK caches discovery metadata and overridden callback masks. Transform access, state queries,
cached input and native trait existence checks allocate no managed objects after warmup. Name lookup,
entity creation, text/texture changes and user code are not promised allocation-free.

## Configuration and hot paths

Each native view exposes `GetField<T>(name)` / `SetField<T>(name, value)` using the native Reflect()
schema, with float, int, bool, string, Vector2 and Vector3 values. `SetAssetField` validates portable
resource-relative identities. Use these for setup, not per-frame animation: they encode field names
and box values. Prefer the strongly typed live operations for audio, sprites, body motion and widgets.
Body.Configure sets initial settings, before Awake; collider.Configure plus RefreshShape applies
live shape changes. Generic reflection is not a substitute for a setter's asset-cache side effects.

Native actions are zero-to-one strengths. Compose a signed axis as Right.Strength - Left.Strength;
use opposite-signed gamepad-axis bindings on the two actions. InputAction.WasPressed fires on a
press edge. The older raw native GetKeyTap fires on release after a press; it is not the same event.
A rebinding screen polls Input.TryGetPressedBinding every frame while it listens (inputs already held
when it starts are ignored until pressed again), then calls InputAction.SetBindings. Input.SaveBindings
returns the whole map as JSON for the game to store, for example under the user's data directory, and
Input.LoadBindings/ResetBindings restore a saved or the authored map.
Behaviour.OnCollision/OnCollisionEnd receive native contact begin/end, OnTriggerEnter/OnTriggerExit
report overlap of a collider configured with `trigger: true` to that trigger's owner (two triggers hear
each other), and destroying a collider, body or entity ends its contacts and overlaps for the survivors, who
can still read the departing entity during the callback. OnRender
participates in the native render pass, and UpdatesWhenPaused opts a controller into paused updates.

## Grid movement and one-way platforms

`GridPathfinder.NextStep` returns the first cell of a shortest four-neighbor route. Pass a row-major
span with the current walkable cells. One `GridPathfinder` instance can service consecutive searches
over changing terrain with reusable scratch storage. An unreachable or blocked target returns `-1`.

`OneWaySurface.TryLand` tests a controller's descending foot sweep against a finite platform, including
slopes. Pass the previous and proposed foot positions and use the earliest reported hit among candidate
platforms. A supported controller can follow the slope with `TryHeight`. The helpers leave movement
state, ladder logic and the choice of simulation timestep with the caller.

`SolidTilemap.Merge` converts a bottom-up row-major solid mask into non-overlapping rectangles. For
native collision, `CreateColliders` places one static box per merged region with a configurable layer
and mask. Pass the lower-left world corner and tile size. The game owns the returned entities and
can rebuild edited areas when loading a room. Rendering, materials and one-way platforms have their
own data and can use these rectangles or the original tile mask.

## Parallax and sprite strips

`ParallaxLayer.Position` offsets an anchor in world space so the camera sees the selected fraction of
its movement. Use zero for a stationary screen layer and one for ordinary world scenery.
`RepeatX` wraps the offset for a repeated strip. Place the neighboring copies a strip width apart.

Assign an atlas texture to a `SpriteRenderer`, then use `SpriteAnimator.Play` and `Update` to cycle
its `SpriteAnimationClip`. Clips describe contiguous uniform frames ordered from the lower left.
They may loop or hold their last frame. Replaying the current clip preserves progress unless an
explicit restart is passed. A game's controller selects clips and owns its gameplay timing.

`AnimationStates<TState>` tracks a named clip, its elapsed time, and a minimum time before ordinary
requests may switch away. Call `Advance` at the simulation rate, use `Select` to handle intents, then
play the selected `Clip` using `SpriteAnimator`. Explicit interrupts can override minimum times.

`GridFlowField` computes shortest-path directions toward a shared goal with one breadth-first pass.
Rebuild when the walkable mask or goal changes, then call `Next` independently for each agent.
`PixelMask` provides clipped rectangular and disk occupancy edits. Read its rows when updating a
terrain mesh or a pool of sprites and query the same mask for collision.

`SpriteColumns` reuses one sprite per vertical span. Set the span bounds, tint, and horizontal texture
interval independently for each column. The caller supplies projection, wall sampling, and depth
ordering. Equal top and bottom values hide a column without destroying it.

## Streaming world state

`ChunkCoordinate.FromCell` uses floor division, including for negative cells. A `ChunkWindow<T>`
retains a square neighborhood and gives the game load and release hooks for its contents. Repeated
positions do not rebuild it. A failed load rolls back new entries, preserving the previous window.
Keep persistent edits outside the window so revisiting a released chunk can reconstruct them.

`SceneHandoff<T>` queues a scene switch with a managed snapshot. Keep the handoff in the game session,
then consume it once from the next scene's `OnAwake`. Use values or serializable data in the snapshot
as the old scene owns the entities and native components that it releases.

Core-only renderer buffers, OS/editor integration
and native module ownership are intentionally not public gameplay APIs. See [coverage](csharp-parity.md).

`Scripts/VerifyCSharp.ps1` tests native ownership, lifecycle, serialization, thread misuse, exceptions,
UTF-8 bindings and allocation. `Scripts/VerifyCSharpEditor.ps1` builds/exports a fresh fixture and runs
its C# update with invalid system DOTNET_ROOT settings and a minimal PATH, checking that framework
and scripts actually load from the package. This is runtime-isolation testing, not clean-VM Windows
prerequisite certification. The host uses the official
[explicit dotnet_root initialization contract](https://github.com/dotnet/runtime/blob/main/docs/design/features/native-hosting.md).

See the [0.43.0 verification record](csharp-verification.md) for executed checks and remaining
certification boundaries.
