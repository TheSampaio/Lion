# Lion Arcade Collection

Ten standalone C# games for the first tier of the [stress-test catalog](../Docs/Games/stress-test-catalog.md).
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

## Build and verify

Build the Lion solution in Debug, Release and Shipping. From the repository root, run one game or the
collection in order. Use a fresh destination for a new export. Each subfolder contains its executable
and the files that executable requires. Keep the subfolder intact when copying it.

```powershell
foreach ($game in 6..10) {
    Scripts/VerifyArcade.ps1 -Game $game -ExportDirectory Build/ArcadeCollection-06-10
}
```

The verifier compiles in Debug and Release, exports with Shipping Mane, and sends normal input to
the owned Windows player. It saves screenshots, the latest observed state, and `Peak.json` under
`Build/Verification/Arcade`. For Shard Breaker, Last Stand and City Shield, pass `-Campaign` to
drive through all three stages. Pass `-Presentation` for a shorter title, play and pause check. Pass
`-PlayerDirectory` to test an existing export.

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

The preparation script regenerates the original geometric artwork, synthesized score and cues, and
copies the common runtime and engine font into each standalone project. Checked-in assets work without
regeneration. Edit the common runtime in `Scripts/Arcade/ArcadeGame.cs`, then synchronize the copies
with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game <1-10>` for each affected game.
