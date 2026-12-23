# Engine stress-test game catalog

Fifty games that push Lion from its simplest loop to its limits, ordered from easiest to most complex.
Each one is modelled on a famous game that introduced or defined its genre, which makes each one a known
benchmark: if Lion can carry a game built on that design, it can carry that genre.

This file is a work queue for agents building the games. Build them in order: later entries assume what
the earlier ones proved, and an engine gap found early is cheaper to close than one found late.

## Rules for every game

- **Original work, not a copy.** The reference game names the *design* being measured: its mechanics,
  genre and difficulty. Every game gets its own name (the working titles below are a starting point),
  its own characters, art, sound, music, text and level layouts. Do not reuse the reference's name,
  characters, logos, sprites, sounds, music, maps or level designs, and do not imitate its look. Generate
  or author assets for the game, the way `Scripts/GeneratedArt` and the Brickout content scripts do.
- **One project per game** under `Games/NN-slug/` (for example `Games/07-drift-rocks/`), created and built
  with Mane like any user project. Prefer C# gameplay through the public `Lion.Engine` SDK; add native
  components only when a game genuinely needs native speed, and say why in the game's README.
- **The engine stays general.** A game that needs something Lion lacks (see the last column) gets it as a
  reusable engine or SDK capability with tests and documentation, in its own commit, before the game uses
  it. Game-specific behavior stays in the game. When the boundary is unclear, ask the owner.
- **Build with the Lion MCP server.** Register `lion-mcp.exe` ([guide](../Tools/mcp.md)) to look up the API,
  compile, run, play and screenshot a game without the editor's window.
- **Verified, like Aster Circuit.** Each game ships a README (controls, rules, what it proves) and an
  automated check in the style of `Scripts/VerifyAsterCircuit.ps1`: export it, drive it through its main
  path, and assert the outcome. Record frame time and entity count at its heaviest moment.
- **Delivery** follows `AGENTS.md`: work on `develop`, atomic commits, bump `kVersion` for engine changes,
  verify all three configurations, inspect visual changes with screenshots, and push verified work.

## The catalog

Columns: the working title, the design it is measured against, what to build, and the engine limits it
stresses. "Gap" marks a capability Lion does not have yet and the game will need.

### Tier 1: single-screen fundamentals

| # | Working title | Reference design | Build | Stresses in Lion |
|---|---|---|---|---|
| 1 | Paddle Duel | Pong (1972) | Two paddles, one ball, score to 11, local two-player and a simple AI | Input actions, kinematic bodies, restitution, text UI, scene restart |
| 2 | Shard Breaker | Breakout (1976) | Brick wall, paddle angle control, lives, speed-up per hit | Contact begin/end, entity destruction mid-step, audio one-shots; compare against the built-in Brickout |
| 3 | Coil | Snake / Blockade (1976) | Grid snake, growth, self-collision, speed levels, high score | Fixed-step grid movement, allocation-free updates, persisted high score |
| 4 | Ricochet Tanks | Combat (1977) | Two tanks, rotating turrets, bouncing shells, destructible cover | Rotated bodies, bullet ricochet, collision layers (shells ignore owner), split input |
| 5 | Last Stand | Space Invaders (1978) | Marching formation, descending waves, shields that erode, UFO bonus | 55+ entities moving in step, erodible shields, overlap queries |
| 6 | Soft Touchdown | Lunar Lander (1979) | Thrust, rotation, fuel, landing pads with speed/angle limits | Forces vs impulses, gravity, terrain colliders, HUD gauges |
| 7 | Drift Rocks | Asteroids (1979) | Inertia ship, screen wrap, rocks that split, saucers | Screen wraparound, spawning/destroying many bodies, circle casts for the hyperspace check |
| 8 | City Shield | Missile Command (1980) | Mouse-aimed interceptors, expanding blast radii, chain reactions | Mouse input, growing overlap circles, many simultaneous triggers |
| 9 | Crossing | Frogger (1981) | Lanes of traffic, riding logs, timer, home slots | Trigger zones, riding moving platforms, lane spawners |
| 10 | Swarm Formation | Galaga (1981) | Formation entry paths, dive attacks, tractor capture, dual ship | Scripted curved paths, enemy state machines, sprite flipping |

### Tier 2: arcade systems

| # | Working title | Reference design | Build | Stresses in Lion |
|---|---|---|---|---|
| 11 | Garden Crawler | Centipede (1981) | Segmented enemy that splits, mushroom field, spider, flea | Segment chains, grid obstacles, hundreds of static colliders |
| 12 | Block Fall | Tetris (1984) | Rotation system with wall kicks, hold, preview, line clears, levels | Pure grid logic, input repeat (DAS/ARR), UI-heavy scene, no physics |
| 13 | Maze Muncher | Pac-Man (1980) | Maze, pellets, four chasers with distinct targeting and modes | Grid pathfinding (Gap: reusable grid/pathfinding helper), AI timers |
| 14 | Girder Climb | Donkey Kong (1981) | Sloped girders, ladders, rolling barrels, hammer power-up | Ladders vs gravity, sloped platforms, one-way platforms (Gap) |
| 15 | Sky Lancers | Joust (1982) | Flap-based flight, height-decides-the-joust collisions, eggs | Impulse flight, contact normals, wraparound, enemy respawn |
| 16 | Burrow | Dig Dug (1982) | Tunnels carved into the ground, inflating enemies, falling rocks | Runtime-carved terrain, enemies pathing through carved tunnels |
| 17 | Pyramid Hopper | Q*bert (1982) | Isometric cube pyramid, cubes change color, hopping enemies | Isometric projection and draw ordering, jump arcs between cells |
| 18 | Overrun | Robotron: 2084 (1982) | Twin-stick movement and fire, hundreds of enemies, rescue humans | Entity count and per-frame cost at scale, gamepad sticks, layer filtering |
| 19 | Scanner Patrol | Defender (1981) | Horizontally scrolling looping world, radar minimap, abductions | Wide wrapping world, camera follow, minimap rendering of far entities |
| 20 | Fuse Grid | Bomberman (1983) | Grid bombs, cross-shaped chained blasts, destructible blocks, 4 players | Chain reactions in one frame, destruction endings, local multiplayer |

### Tier 3: worlds and genres

| # | Working title | Reference design | Build | Stresses in Lion |
|---|---|---|---|---|
| 21 | Hole Runner | Lode Runner (1983) | Dig holes that refill, gold, guard AI, built-in level editor | Timed terrain changes, AI climbing/falling, saving user-made levels |
| 22 | Rockfall | Boulder Dash (1984) | Cave of falling boulders and gems, cellular physics rules, exits | Cellular-automaton update over a large grid, deterministic order |
| 23 | Bubble Twins | Bubble Bobble (1986) | Trap enemies in bubbles, bubble platforms, 100 single screens | Many short scenes, bubble physics, co-op, scene transitions |
| 24 | Crypt Delvers | Gauntlet (1985) | Four-player dungeon crawl, monster generators, keys, food | Crowds of enemies, scrolling dungeon, shared camera for 4 players |
| 25 | Vector Wing | Gradius (1985) | Side-scrolling shooter, power-up bar, trailing options, bosses | Scrolling backgrounds and parallax (Gap), bullet patterns, followers |
| 26 | Grave March | Ghosts 'n Goblins (1985) | Fixed-arc jumps, armor that breaks, weapon pickups, hard bosses | Committed jump physics, damage states, checkpoint respawn |
| 27 | Pipe Plumber | Super Mario Bros. (1985) | Scrolling platformer, run momentum, stomp, power-ups, flagpole | Tile-based levels (Gap: tilemap with merged colliders), camera, momentum |
| 28 | Shrine Quest | The Legend of Zelda (1986) | Top-down overworld of rooms, dungeons, items that open paths, save | Room transitions, inventory, item gating, save files |
| 29 | Night Hunter | Castlevania (1986) | Whip combat with reach, stairs, subweapons, knockback, bosses | Stairs as movement mode, hitbox timing, sprite animation (Gap) |
| 30 | Deep Station | Metroid (1986) | Nonlinear map, ability gating, room-by-room scrolling, save rooms | Interconnected scenes, persistent world state, map tracking |

### Tier 4: precision and depth

| # | Working title | Reference design | Build | Stresses in Lion |
|---|---|---|---|---|
| 31 | Fireline | Contra (1987) | Run-and-gun with 8-way aim, spread weapons, co-op, vertical stages | Projectile volume, 8-way input, mixed scrolling directions |
| 32 | Pulse Ship | R-Type (1987) | Charge shot, detachable shield pod, screen-sized bosses | Large multi-part bosses (compound colliders), charge input timing |
| 33 | Circuit Knight | Mega Man 2 (1988) | Pick stage order, steal boss weapons, weapon switching, precise hitboxes | Weapon/energy systems, boss patterns, ladders, frame-precise collision |
| 34 | Palace Escape | Prince of Persia (1989) | Fluid animation, ledge grabs, traps, sword duels, time limit | Animation-driven movement (Gap: animation state machine), ledge queries with casts |
| 35 | Grid City | SimCity (1989) | Zoning, power and roads, growth simulation, budget, disasters | Large tile simulation, UI panels and charts, long save games |
| 36 | Walkers | Lemmings (1991) | Dozens of autonomous walkers, assignable skills, diggable terrain | Pixel-level destructible terrain (Gap), many agents, speed-up |
| 37 | Velocity Hog | Sonic the Hedgehog (1991) | High speed, slopes, loops, springs, scattered rings on hit | Slope-aligned movement, fast bodies tunnelling, camera look-ahead |
| 38 | Arcade Brawl | Street Fighter II (1991) | 1v1 fighter, motion inputs, combos, hit/hurt boxes, round flow | Input buffer and motion parsing, frame data, deterministic fixed step |
| 39 | Corridor | Wolfenstein 3D (1992) | Grid raycast first-person maze, doors, enemies, pickups | A pseudo-3D renderer from 2D (Gap: per-column draw or render-to-texture API) |
| 40 | Sand Command | Dune II (1992) | RTS: harvest, build base, train units, box-select, fog of war | Group pathfinding, selection, fog rendering, hundreds of units |

### Tier 5: limits

| # | Working title | Reference design | Build | Stresses in Lion |
|---|---|---|---|---|
| 41 | Ring Quest | Secret of Mana (1993) | Action RPG, real-time combat with stamina, ring menu, three-member party | Party AI, radial menus, RPG data, dialogue |
| 42 | Abyss Station | Super Metroid (1994) | Large interconnected map, auto-map, many abilities, secrets | World streaming across scenes, map screen, rich save state |
| 43 | Trench Wars | Worms (1995) | Turn-based teams, destructible terrain, wind, weapon arsenal | Destructible terrain with physics, projectile trajectories, turn flow |
| 44 | Timefall | Chrono Trigger (1995) | JRPG with battles on the field map, combo techniques, multiple endings | Cutscene scripting, dialogue system, branching story state |
| 45 | Pocket Tamers | Pokémon Red/Blue (1996) | Overworld, turn-based creature battles, data-driven species, trading save | Data-driven content at scale, menus, battle state machine, save |
| 46 | Ember Depths | Diablo (1996) | Isometric action RPG, procedural dungeons, loot tables, town | Isometric sorting, procedural generation, item database |
| 47 | Night Castle | Castlevania: Symphony of the Night (1997) | Metroidvania RPG with levels, equipment, inventory, huge castle | Everything from 29 and 42 combined, plus stats and equipment |
| 48 | Gridlock | Grand Theft Auto (1997) | Top-down open city, vehicles, pedestrians, police response | City-scale streaming, vehicle handling, crowds, wanted state |
| 49 | Cave Diver | Spelunky (2008) | Procedural platformer caves, physical items, shops, permadeath | Procedural tile levels, item physics, run-based saves |
| 50 | Dig World | Terraria (2011) | Huge destructible tile world, mining, crafting, lighting, bosses | Chunked world streaming, tile lighting, crafting data, peak memory |

## Engine gaps expected along the way

These were the capability targets for the catalog. See the [collection results](../../Games/README.md)
and the [current C# SDK coverage](../Scripting/csharp-gameplay.md) for the shipped implementations and checks.

- **Tilemaps** with merged colliders, one-way platforms and slopes (13, 14, 27 onward).
- **Sprite animation**: clips, frame events and a state machine (29, 34, and most later games).
- **Camera** behaviors: dead zone, look-ahead, bounds, multiple targets, parallax layers (19, 24, 25, 37).
- **Grid pathfinding** and steering for many agents (13, 36, 40).
- **Destructible terrain** at tile and pixel level (16, 36, 43, 50).
- **Render-to-texture** or per-column drawing for custom renderers and minimaps (19, 39).
- **Compound colliders** and polygon shapes for large multi-part bodies (32, 37).
- **Save system** conventions over the existing .NET file access (21, 28, 35, 45).
- **World streaming** across scenes and chunks (42, 48, 50).
