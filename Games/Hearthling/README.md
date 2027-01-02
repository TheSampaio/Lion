# Hearthling

A modern virtual pet for Lion. Raise an original creature from egg to old age. You choose its species,
name, look and personality. It acts on its own like a Sims character, but it cannot shop, cure itself or
clean its home. The pet lives in real time, can fall ill and can die early when neglected, though that takes
real neglect. When it dies, the memorial keeps it, and the next generation inherits your home.

Each species has an illustrated sprite sheet with idle, closed-eye, happy and eating poses. The game
combines these poses with continuous breathing, movement and growth, along with the pet's chosen coat,
markings, eye color, and accessories. The house interiors, minigames, and HUD use shared texture atlases.

The interface uses Lato and Alice bitmap atlases, Kenney Input Prompts for keyboard hints, and selected
Material Design Icons from Lion's existing icon library. License texts are included beside the atlases.

| Document | Content |
| --- | --- |
| [GDD](Docs/GDD.md) | The design: pet, needs, illness, life cycle, autonomy, economy, screens |
| [Specifications](Docs/Specs) | Numbered, testable requirements, written before the code (spec-driven development) |
| [Design](Docs/Design.md) | Architecture, simulation stepping, data files and decisions |
| [Tasks](Docs/Tasks.md) | Traceability from requirements to code and tests, and what comes next |

## Play

Open the folder in Mane, choose **Compile**, then **Play**. With the Lion MCP server, `lion_run` with
`Games/Hearthling` does the same.

| Key | Home action |
| --- | --- |
| F, D, P, G, B | Feed, drink, pet, play, bathe |
| C, S, M, W | Clean, sleep or wake, medicine, fill the bowls |
| 1 to 7, Escape | Shop, items, wardrobe, vet, games, status, settings, back home |
| F9, F10 | Development players only: skip one pet hour or one pet day |

Pet time is real time at Normal pace, so a whole life takes about four weeks. Settings offers half and
double pace. These environment variables help when testing:

- `HEARTHLING_TIME_SCALE` multiplies time.
- `HEARTHLING_SAVE_DIR` moves the save out of `%APPDATA%\Hearthling`.
- `HEARTHLING_SEED` fixes the random seed of a new world.

## Test

```bat
dotnet run --project Games\Hearthling\Tests
```

The headless suite compiles `Assets/Scripts/Sim` alone and lives through whole lives in seconds. Each test
names the requirements it proves. `Tests/UiChecklist.md` checks the screens in a running player.
