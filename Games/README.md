# Lion Arcade Collection

Fifty standalone C# games from the [stress-test catalog](../Docs/Games/stress-test-catalog.md).
Each folder can be opened in Mane. Choose **Compile**, then **Play**. The projects use the public
Lion.Engine SDK and the packaged native scene-player bootstrap.

| Game | Design | Engine exercised |
| --- | --- | --- |
| [01 Paddle Duel](01-paddle-duel/README.md) | [GDD](01-paddle-duel/GDD.md) | Split input, kinematic paddles, dynamic restitution, pause and scene reload |
| [02 Shard Breaker](02-shard-breaker/README.md) | [GDD](02-shard-breaker/GDD.md) | Native contacts, deferred destruction, aimed returns and one-shot audio |
| [03 Coil](03-coil/README.md) | [GDD](03-coil/GDD.md) | Fixed-step grid, preallocated body and draw state, persistent best scores |
| [04 Ricochet Tanks](04-ricochet-tanks/README.md) | [GDD](04-ricochet-tanks/GDD.md) | Rotated native colliders and sweeps, layer filtering, shell restitution |
| [05 Last Stand](05-last-stand/README.md) | [GDD](05-last-stand/GDD.md) | Fifty-five marching drones, query-only colliders, projectile pool and erodible shields |
| [06 Soft Touchdown](06-soft-touchdown/README.md) | [GDD](06-soft-touchdown/GDD.md) | Gravity, continuous forces, a braking impulse and native pad contacts |
| [07 Drift Rocks](07-drift-rocks/README.md) | [GDD](07-drift-rocks/GDD.md) | Inertia, screen wrapping, split bodies and circle sweeps |
| [08 City Shield](08-city-shield/README.md) | [GDD](08-city-shield/GDD.md) | Pointer input, projectile pools and chained expanding overlaps |
| [09 Crossing](09-crossing/README.md) | [GDD](09-crossing/GDD.md) | Moving rafts, traffic lanes, mooring triggers and platform carry |
| [10 Swarm Formation](10-swarm-formation/README.md) | [GDD](10-swarm-formation/GDD.md) | Curved entry, diving states, sprite flipping, capture and dual fire |
| [11 Garden Crawler](11-garden-crawler/README.md) | [GDD](11-garden-crawler/GDD.md) | Segmented enemies, reusable projectile slots and query-only grow beds |
| [12 Block Fall](12-block-fall/README.md) | [GDD](12-block-fall/GDD.md) | Rotation kicks, held input repeat and grid rendering |
| [13 Maze Muncher](13-maze-muncher/README.md) | [GDD](13-maze-muncher/GDD.md) | SDK grid routing, pursuit policies and timed overload |
| [14 Girder Climb](14-girder-climb/README.md) | [GDD](14-girder-climb/GDD.md) | One-way slopes, ladders and rolling obstacles |
| [15 Sky Lancers](15-sky-lancers/README.md) | [GDD](15-sky-lancers/GDD.md) | Flap impulses, contact normals, wraparound and hatching eggs |
| [16 Burrow](16-burrow/README.md) | [GDD](16-burrow/GDD.md) | Runtime carving, routes through mutable terrain and falling rocks |
| [17 Pyramid Hopper](17-pyramid-hopper/README.md) | [GDD](17-pyramid-hopper/GDD.md) | Isometric depth ordering, hop arcs and color states |
| [18 Overrun](18-overrun/README.md) | [GDD](18-overrun/GDD.md) | Layer-filtered crowd queries, twin sticks and pooled projectiles |
| [19 Scanner Patrol](19-scanner-patrol/README.md) | [GDD](19-scanner-patrol/GDD.md) | Looping world, live camera, radar and timed abduction |
| [20 Fuse Grid](20-fuse-grid/README.md) | [GDD](20-fuse-grid/GDD.md) | Local four-player input, chain reactions and grid destruction |
| [21 Hole Runner](21-hole-runner/README.md) | [GDD](21-hole-runner/GDD.md) | Timed terrain, altered routes and a persistent level workshop |
| [22 Rockfall](22-rockfall/README.md) | [GDD](22-rockfall/GDD.md) | Deterministic cave updates, gravity and rolling objects on a large grid |
| [23 Bubble Twins](23-bubble-twins/README.md) | [GDD](23-bubble-twins/GDD.md) | One hundred standalone scenes, two local inputs and transient bubble platforms |
| [24 Crypt Delvers](24-crypt-delvers/README.md) | [GDD](24-crypt-delvers/GDD.md) | Four-player shared camera, native casts and crowds of altar spawns |
| [25 Vector Wing](25-vector-wing/README.md) | [GDD](25-vector-wing/GDD.md) | Repeating parallax, patterned volleys and delayed followers |
| [26 Grave March](26-grave-march/README.md) | [GDD](26-grave-march/GDD.md) | Committed jump arcs, armor loss, weapon pickups and waystone respawns |
| [27 Pipe Plumber](27-pipe-plumber/README.md) | [GDD](27-pipe-plumber/GDD.md) | Merged tilemap colliders, swept movement and a scrolling camera |
| [28 Shrine Quest](28-shrine-quest/README.md) | [GDD](28-shrine-quest/GDD.md) | Branching rooms, relic gates and persistent inventory |
| [29 Night Hunter](29-night-hunter/README.md) | [GDD](29-night-hunter/GDD.md) | Stair controller, atlas clips, timed chain reach and knockback |
| [30 Deep Station](30-deep-station/README.md) | [GDD](30-deep-station/GDD.md) | Ability-gated station, visited map, camera transitions and recovery checkpoints |
| [31 Fireline](31-fireline/README.md) | [GDD](31-fireline/GDD.md) | Eight-way fire, projectile pools, local co-op and mixed scrolling |
| [32 Pulse Ship](32-pulse-ship/README.md) | [GDD](32-pulse-ship/GDD.md) | Held-charge timing, detachable pod and native sweeps against moving lobes |
| [33 Circuit Knight](33-circuit-knight/README.md) | [GDD](33-circuit-knight/GDD.md) | Route selection, keeper tools, ladders and swept hit areas |
| [34 Palace Escape](34-palace-escape/README.md) | [GDD](34-palace-escape/GDD.md) | Locked atlas states, ledge casts, traps and timed duels |
| [35 Grid City](35-grid-city/README.md) | [GDD](35-grid-city/GDD.md) | Zoning, electrical reach, budgets, storms and persisted city grids |
| [36 Walkers](36-walkers/README.md) | [GDD](36-walkers/GDD.md) | Editable pixel terrain, walker jobs and simulation speed-up |
| [37 Velocity Hog](37-velocity-hog/README.md) | [GDD](37-velocity-hog/GDD.md) | High-speed slope movement, spring launches, loop and look-ahead camera |
| [38 Arcade Brawl](38-arcade-brawl/README.md) | [GDD](38-arcade-brawl/GDD.md) | Fixed-step input history, move frames, contact trades and rounds |
| [39 Corridor](39-corridor/README.md) | [GDD](39-corridor/GDD.md) | Textured sprite columns, DDA rays, gated doors and depth-tested sprites |
| [40 Sand Command](40-sand-command/README.md) | [GDD](40-sand-command/GDD.md) | Group flow fields, harvesters, build orders, box selection and fog |
| [41 Ring Quest](41-ring-quest/README.md) | [GDD](41-ring-quest/GDD.md) | Three-member party AI, stamina, radial commands and dialogue |
| [42 Abyss Station](42-abyss-station/README.md) | [GDD](42-abyss-station/GDD.md) | Twenty-four streamed scenes, ability gates, chart and checkpoint |
| [43 Trench Wars](43-trench-wars/README.md) | [GDD](43-trench-wars/GDD.md) | Turn rotation, wind, pixel destruction and knockback |
| [44 Timefall](44-timefall/README.md) | [GDD](44-timefall/GDD.md) | In-place battles, party turns, linked moves and branching dialogue |
| [45 Pocket Tamers](45-pocket-tamers/README.md) | [GDD](45-pocket-tamers/GDD.md) | Species catalog, indexed atlas, tame loop, guide save and exchange cards |
| [46 Ember Depths](46-ember-depths/README.md) | [GDD](46-ember-depths/GDD.md) | Isometric ordering, generated rooms, loot data and equipment |
| [47 Night Castle](47-night-castle/README.md) | [GDD](47-night-castle/GDD.md) | Twenty linked scenes, animated weapon reach, XP, gear and save |
| [48 Gridlock](48-gridlock/README.md) | [GDD](48-gridlock/GDD.md) | Streamed districts, cart handling, crowds and traffic response |
| [49 Cave Diver](49-cave-diver/README.md) | [GDD](49-cave-diver/GDD.md) | Seeded cave layout, native item physics, shop and expedition ledger |
| [50 Dig World](50-dig-world/README.md) | [GDD](50-dig-world/GDD.md) | Bounded tile streaming, sparse terrain edits, lighting and crafting |

## Standalone projects

| Game | Design | Engine exercised |
| --- | --- | --- |
| [Hearthling](Hearthling/README.md) | [GDD](Hearthling/Docs/GDD.md), [specs](Hearthling/Docs/Specs) | A real-time virtual pet with a whole life cycle, Sims-like autonomy, illness, an economy, offline catch-up and atomic saves, built with spec-driven development and a headless test suite |

## Build and verify

Build the Lion solution in Debug, Release and Shipping. From the repository root, run one game or the
collection in order. Use a fresh destination for a new export. Each subfolder contains its executable
and the files that executable requires. Keep the subfolder intact when copying it.

```powershell
foreach ($game in 6..10) {
    Scripts/VerifyArcade.ps1 -Game $game -ExportDirectory Build/ArcadeCollection-06-10
}
```

The first-tier verifier compiles in Debug and Release, exports with Shipping Mane, and sends normal input to
the owned Windows player. It saves screenshots, the latest observed state, and `Peak.json` under
`Build/Verification/Arcade`. For Shard Breaker, Last Stand and City Shield, pass `-Campaign` to
drive through all three stages. Pass `-Presentation` for a shorter title, play and pause check. Pass
`-PlayerDirectory` to test an existing export.

For the second tier, the verifier uses Lion MCP. It runs a Release development export, drives the
game through player input, captures the actual framebuffer and records `Peak.json`. It then exports
the standalone Shipping package and verifies that its menu loads and its window closes cleanly.

```powershell
foreach ($game in 11..20) {
    Scripts/VerifyArcadeTierTwo.ps1 -Game $game
}
```

The default destinations are `Build/ArcadeCollection-11-20` for packages, `Build/ArcadeShowcase-11-20`
for PNG captures, and `Build/Verification/Arcade` for telemetry. Use a fresh `-ExportDirectory` for
repeat exports, or use `-SkipExport` to rerun the Release gameplay check and screenshot. Optional
`-CompactRuntime` uses Windows file compression on each packaged .NET runtime.

The third batch uses the same MCP workflow with input scenarios for each game. The level editor and
save tests use an isolated profile under their verification directory. The default destinations for
this batch are `Build/ArcadeCollection-21-30` and `Build/ArcadeShowcase-21-30`.

```powershell
foreach ($game in 21..30) {
    Scripts/VerifyArcadeTierThree.ps1 -Game $game
}
```

Use the same build-and-play workflow for the fourth batch. Executables are written to
`Build/ArcadeCollection-31-40` and framebuffer captures to `Build/ArcadeShowcase-31-40` by default.

```powershell
foreach ($game in 31..40) {
    Scripts/VerifyArcadeTierFour.ps1 -Game $game
}
```

The final batch extends the workflow with native scene transfers, streamed chunks, and save/resume
checks. It writes Windows packages to `Build/ArcadeCollection-41-50` and PNGs to
`Build/ArcadeShowcase-41-50` by default.

```powershell
foreach ($game in 41..50) {
    Scripts/VerifyArcadeTierFive.ps1 -Game $game
}
```

## Lion 0.55.1 benchmark

| Game | Peak entities | Largest frame interval at peak | Verified Shipping path |
| --- | ---: | ---: | --- |
| Paddle Duel | 48 | 23.93 ms | Split drive, paddle and rail contacts, pause, win at eleven, retry and CPU tracking in both modes |
| Shard Breaker | 62 | 18.34 ms | Contact begin and end, audio one-shots, first two banks cleared, cell depletion and retry. The campaign check reached the third bank with two minerals left at defeat. |
| Coil | 96 | 4.02 ms | Growth, level change, burnout, record restored in a new process and Reactor mode isolation |
| Ricochet Tanks | 37 | 0.71 ms | Split drive, a rotated sweep against cover, ricochets, cover collapse, three round wins and retry |
| Last Stand | 169 | 0.18 ms | Formation, erosion, bonus couriers and retry. The campaign check cleared waves one and two and reached defeat with six drones left in wave three. |
| Soft Touchdown | 46 | 25.92 ms | Native descent, thrust, brake impulse, pad landing, second site and hard-impact retry |
| Drift Rocks | 64 | 0.17 ms | Ore split, acceleration and coast, queried jump, wraparound, saucer and restart |
| City Shield | 155 | 30.35 ms | Native mouse input, chained deflection, all three squalls cleared and restart |
| Crossing | 184 | 30.93 ms | Grid hops, moving raft carry, native mooring trigger, delivery, timeout and restart |
| Swarm Formation | 102 | 31.26 ms | Curved entry, dive, tractor capture, shooting the carrier, paired fire and restart |

These are observed update intervals from local Windows runs with verification enabled.
They include host scheduling and observation costs. The entity count includes pools, menus and
entities scheduled for removal, so it can peak during a wave transition.

## Lion 0.57.0 benchmark

| Game | Peak entities | Largest frame interval at peak | Verified Release gameplay |
| --- | ---: | ---: | --- |
| Garden Crawler | 385 | 3.20 ms | Ship movement, pulse casting and mushroom destruction |
| Block Fall | 243 | 29.94 ms | Repeated movement, hold, rotation and two piece locks |
| Maze Muncher | 370 | 33.52 ms | Bead collection, overload and pursuit routing |
| Girder Climb | 169 | 34.75 ms | Ladder climb, jump and a live rolling drum |
| Sky Lancers | 65 | 34.35 ms | Repeated flap impulses, lift and steering |
| Burrow | 406 | 43.44 ms | Terrain carving and release of a falling rock |
| Pyramid Hopper | 58 | 39.79 ms | Repeated isometric hops and face tuning |
| Overrun | 310 | 37.44 ms | Independent movement and fire, filtered hits and a civilian rescue |
| Scanner Patrol | 113 | 35.03 ms | World wrap, camera tracking and a raider abduction |
| Fuse Grid | 356 | 0.99 ms | Two-charge chain, destructible cover and four independent local inputs |

The second-tier values come from the Release player driven by MCP, including host scheduling and
observation costs. All ten Shipping packages also passed the independent startup and exit checks.

## Lion 0.58.0 benchmark

| Game | Peak entities | Largest frame interval at peak | Verified Release gameplay |
| --- | ---: | ---: | --- |
| Hole Runner | 623 | 36.11 ms | Ingots, digging, timed refill, workshop save and play-testing |
| Rockfall | 950 | 28.41 ms | Crystal pickup, dirt cutting and repeated tile falls |
| Bubble Twins | 118 | 28.09 ms | A jump, two traps and pops, and the second scene retaining campaign state |
| Crypt Delvers | 186 | 50.73 ms | Active spawners, camera movement, a key gate and four independent local casters |
| Vector Wing | 117 | 88.27 ms | Cell pickup, module equip, weapon fire and independent parallax layers |
| Grave March | 112 | 33.63 ms | Relic pickup, repeated attacks and a committed jump |
| Pipe Plumber | 241 | 42.31 ms | Merged native colliders, running, jumping and pressure shield pickup |
| Shrine Quest | 96 | 41.28 ms | Relic pickup, room transition, save and continue |
| Night Hunter | 126 | 38.31 ms | Atlas updates, chain strike and crescent release |
| Deep Station | 112 | 42.47 ms | Leap coil, station chart, bay transfer, save and resume |

These are peak observed callback intervals from the local Release sessions. The 88.27 ms Vector Wing
sample includes host scheduling and is recorded as measured. The Shipping checks separately verified
startup and clean exit for every title.

## Lion 0.59.0 benchmark

| Game | Peak entities | Largest frame interval at peak | Verified Release gameplay |
| --- | ---: | ---: | --- |
| Fireline | 239 | 65.28 ms | Fan module pickup, diagonal fire and a jump |
| Pulse Ship | 164 | 32.17 ms | Charged firing, detached pod and a hit on a native lobe |
| Circuit Knight | 199 | 50.29 ms | Selecting the third switchyard first, attacking a keeper and jumping |
| Palace Escape | 136 | 49.44 ms | Moving, timing a strike, jumping, updating the animation and triggering trap cycles |
| Grid City | 892 | 38.69 ms | Zoning, power, growth, storm damage, save and continue |
| Walkers | 298 | 4.61 ms | Pixel carving, bridge building and accelerated walker updates |
| Velocity Hog | 246 | 45.81 ms | High-speed slope motion, token collection and a spring launch |
| Arcade Brawl | 64 | 26.60 ms | Round startup, strikes and a quarter-circle input |
| Corridor | 506 | 37.65 ms | First-person projection, pickup, door traversal and shooting |
| Sand Command | 895 | 2.63 ms | Harvesting, box selection, formation order, turret, training and explored fog |

These are observed callback intervals from Release player runs on the same Windows workspace, including
host scheduling and observation costs. All ten standalone Shipping players passed startup and exit checks.

## Lion 0.60.0 benchmark

| Game | Peak entities | Largest frame interval at peak | Verified Release gameplay |
| --- | ---: | ---: | --- |
| Ring Quest | 142 | 55.62 ms | Garden dialogue, stamina combat, seed pickup and a party command through the radial menu |
| Abyss Station | 149 | 33.44 ms | Native room transition, retained systems, map and save restore |
| Trench Wars | 165 | 8.21 ms | Charged shot, terrain erosion and turn advance |
| Timefall | 82 | 44.16 ms | Dialogue choice, on-field battle, linked triad and return to exploration |
| Pocket Tamers | 106 | 53.45 ms | Battle, taming, card exchange and restoration of an imported species |
| Ember Depths | 541 | 67.49 ms | Procedural vault entry, loot pickup, equipment and melee |
| Night Castle | 142 | 6.13 ms | Native room streaming, relic, equipment, map and checkpoint restore |
| Gridlock | 674 | 0.23 ms | Driving, delivery, traffic response and eviction of distant districts |
| Cave Diver | 219 | 62.93 ms | Procedural cave, shop, physical pickup and throwing, treasure and jumps |
| Dig World | 416 | 30.91 ms | Mining, recipes, torch placement, chunk eviction and edit restoration |

Frame intervals come from the local Release player, including host scheduling and observation costs.
The Dig World session sampled a peak process working set of 117.7 MiB while streaming and editing terrain.
The standalone Shipping check launched each authored startup scene and verified a clean exit.

The preparation script regenerates the original geometric artwork, synthesized score and cues, and
copies the common runtime and engine font into each standalone project. Checked-in assets work without
regeneration. The common runtime lives in `Scripts/Arcade/ArcadeGame.cs`, `TierTwoGame.cs`,
`TierThreeGame.cs`, `TierFourGame.cs`, and `TierFiveGame.cs` in the same directory. Synchronize the project copies with
`Scripts/Arcade/PrepareArcadeGame.ps1` for each affected game.
