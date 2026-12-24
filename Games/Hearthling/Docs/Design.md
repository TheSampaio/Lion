# Hearthling: software design

This document states how the specifications in `Docs/Specs` are met.

## Layers

```text
Assets/Data/*.json         content and balance (source of truth for every number)
Assets/Scripts/Sim/        pure C#: state, rules, autonomy, minigame rules, save store
Assets/Scripts/Game/       Lion presentation: screens, placeholder pet, input, clock adapter
Tests/                     headless test runner over Sim and Data, and the in-game verification script
```

`Sim` has no `using Lion.Engine`. The Lion project compiles both folders into `lion-scripts.dll`. The
test runner (`Tests/Hearthling.Tests.csproj`) compiles `Sim` alone with a reflection-based runner.
Each test carries the requirement IDs it proves.

## Simulation core

`Simulation` owns one `GameState` and one `Catalog`. It is one partial class split by system:
`Simulation.cs` (stepping, needs, mood), `Simulation.Life.cs` (creation, stages, death, generations),
`Simulation.Health.cs` (illness, vet, collapse), `Simulation.Autonomy.cs` (activities, autonomy, commands)
and `Simulation.Economy.cs` (wallet, shop, household, wardrobe, minigame payout). Its public surface is commands plus
`Advance(petSeconds, offline)`. The presentation never writes state.

### State (serialized)

| Type | Holds |
| --- | --- |
| `GameState` | Schema version, random state, pet time, clock origin, weather, generation, wallet, daily streak, settings, best scores, event log, counters, memorial, `Pet`, `Household` |
| `Pet` | Identity, appearance, traits, needs[8], health, weight, age, stage, form, care, lifespan, moodlets, illness, vaccine expiry, current activity, command queue, collapse state, equipment, worn-before set, likes and dislikes, death |
| `Household` | Active house, owned unique items, placed furniture, bowl contents, water stock, mess, consumable counts, toy durability |

Every state type is a plain class with public properties, serialized with `System.Text.Json`. The
random generator is a xorshift64* value whose state is a field of `GameState`, so the generator is saved
with the game (SAVE-03).

### Stepping

`Advance(seconds)` cuts its interval into steps of at most 60 pet seconds (TIME-02). A step runs:

1. Dead: nothing. Egg: age and clock only, then the hatch check (NEED-05, LIFE-01).
2. Continuous rules over `dt`: need decay (`NeedSystem`), activity progress (`ActivityRunner`), comfort
   moving toward its target, illness severity, health, moodlet timers, the collapse countdown and work.
3. Thresholds: an energy of 0 starts floor sleep, a bladder of 0 is an accident, a health of 0 starts the
   collapse, the stage advances, and natural death applies on the sleep transition.
4. Boundaries: with `floor(t / 3600)` before and after the step, each crossed hour runs the illness roll
   and the care sample once. Each crossed day rolls the weather and resets work.
5. Choice: with no current activity, the next queued command starts. If the queue is empty, the pet
   chooses an autonomous activity (`Autonomy`).

Steps never span more than one hour boundary, so the hourly events do not depend on how the time is
split.

### Activities

An `ActivityDef` (from `Activities.json`) has a duration, a total refill per need, a source and a tag.
A running `Activity` copies its refills (adjusted for the item or toy in use) and applies them in
proportion to its progress (AUTO-12). Sleep has no duration: it raises energy at the bed's rate until
the wake rule fires. The work activity keeps the pet away for its duration and pays at the end.

### Autonomy

`Autonomy.Choose` builds the advertised activities from the household (AUTO-03). It scores them with
the urgency curve, trait preferences (`Traits.json` `prefer` by tag) and the night multiplier, adds
seeded noise, and picks with weights among the top three (AUTO-02). Signals (AUTO-05) are computed from
the state on demand, so they are never stale.

### Health

`HealthSystem` holds illness onset (hourly roll over risk factors and cause weights), severity,
escalation, medicine matching, the vet operations, the collapse countdown with the offline grace, and
natural death. The fairness rules are guarded only here: the offline flag goes down from
`Advance(..., offline: true)`.

### Economy and household

`Economy` handles purchases, selling, the daily allowance, debt repayment, work eligibility and
minigame payouts. `Household` handles slots, roles (bowl, water, bed, litter, toy, decor), moving house,
bowl filling, mess and the wardrobe. Unique items (house, furniture, clothing, toys) are a set of owned
ids. Consumables are counts. An item's `uses` turns one purchase into several units, so Soap buys 3
units.

### Minigames

`TreatCatchRound` and `MemoryPairsRound` are deterministic state machines. They are fed time and input
by the screens and seeded from the game's generator. When a round finishes, the screen calls
`Simulation.FinishMinigame(id, coins, score)`, which applies GAME-02.

### Saving

`SaveStore` writes `save.tmp`, moves the current save to `save.bak`, then moves the temporary file into
place. It loads with a fallback from the save to the backup to a new game, and renames corrupt files
(SAVE-01, SAVE-02). The schema version starts at 1. Migrations go in `SaveStore.Migrate`.

## Presentation

`App` is the single Lion behaviour in `Scenes/Main.lnscene`. It loads the catalog through
`Resources.ReadText`, loads or creates the save, runs the offline catch-up and claims the daily
allowance. Each frame it advances the simulation by real time × pace × the `HEARTHLING_TIME_SCALE`
override, and drives the active screen.

- `Ui` creates and owns a screen's entities: boxes, labels, buttons, bars and a pointer and keyboard
  edge reader. Switching screens destroys everything the old screen made. Labels update only when their
  text changes, because changing text rebuilds glyphs. Text goes through `Ui.Clean` (UI-05).
- `PetView` draws the placeholder pet from circles and boxes. It rebuilds only when the species, stage,
  form, appearance or equipment changes, and otherwise moves, blinks and tints the existing shapes.
- Screens (`Game/*Screens.cs`) implement `Build`, `Update` and `Key`. The home screen maps each care action
  to a command or an operation, and shows the result string the simulation returns.
- `App` mirrors the live summary into `[Editable]` fields for automation (UI-08). A presentation exception
  is logged and the screen rebuilt, because an exception would otherwise stop the behaviour and freeze
  the pet's world.
- Development players (`#if DEBUG`) skip ahead with F9 and F10 (UI-09). The automation path cannot set
  environment variables, so these keys are how an agent reaches later life stages in a running player.

## Data files

| File | Content |
| --- | --- |
| `Balance.json` | Starting coins, base rates, illness chance, vet prices, collapse and grace hours, economy constants |
| `Species.json` | Five species: lifespan, ideal weight, need multipliers, disease risk, favourite foods, silhouette |
| `Traits.json` | Twelve traits: opposite, need multipliers, disease risk, activity preferences, refusals, moodlet scale |
| `Stages.json` | Six stages: need, risk and moodlet multipliers |
| `Illnesses.json` | Six illnesses: causes, growth, recovery, need multipliers, comfort, cure, escalation |
| `Weather.json` | Five weather types: weight, comfort, need multipliers, clothing tag, illness cause |
| `Houses.json` | Four houses: price, slots, comfort |
| `Items.json` | Food, snacks, drinks, medicine, hygiene, toys, furniture and clothing with their values |
| `Activities.json` | Autonomous and commanded activities: duration, refills, source, tag |

`Catalog.Validate` rejects data whose cross-references are broken: unknown cures, foods, opposing traits
or starter items. The test suite runs it.

## Risks and decisions

- **Real time against reachability.** A full life takes about four real weeks at Normal pace. The pace
  setting and the time-scale override make whole lives testable, and the headless suite lives several
  lives in seconds.
- **Frame-rate independence.** Rates are per pet hour and integrate over `dt`. Discrete events are tied
  to hour boundaries, not to frames.
- **Offline cost.** Thirty days is 43,200 steps of cheap arithmetic, which takes well under a second.
- **Art later.** Every visual is made in `PetView` and `Ui`. Swapping in sprites does not touch `Sim`.
