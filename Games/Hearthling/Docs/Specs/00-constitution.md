# Hearthling specification constitution

Hearthling is built with spec-driven development. The GDD states intent. Specifications turn that intent
into numbered, testable requirements. `Docs/Design.md` says how the requirements are met. `Docs/Tasks.md`
traces each requirement to its code and its tests.

## Workflow

1. Change the GDD when a design decision changes.
2. Change the specification before the code. A requirement has a stable ID (`NEED-03`). It is never
   renumbered, and a removed requirement is marked *Retired*.
3. Write or update the test named after the requirement, then the code.
4. Update `Docs/Tasks.md`. A requirement counts as done only when its test passes.

## Requirement form

Requirements use EARS phrasing:

- Ubiquitous: "The simulation shall ..."
- Event: "When X, the simulation shall ..."
- State: "While X, the simulation shall ..."
- Unwanted behaviour: "If X, then the simulation shall ..."

Numbers in a requirement are defaults. Their source of truth is the data file or constant the design
names, and a test asserts each one through that source.

## Principles

1. **Simulation is pure.** `Assets/Scripts/Sim` does not reference Lion.Engine. It runs headless and
   deterministically, given a seed and a time sequence, so the test suite can live through whole lives
   in seconds.
2. **Presentation only reads and commands.** `Assets/Scripts/Game` renders state and sends commands. It
   never changes a need, coin or timer directly.
3. **Content is data.** Species, traits, items, illnesses, houses and activities live in
   `Assets/Data/*.json`. Adding content needs no code unless it adds a new kind of behaviour.
4. **Time is explicit.** Every change of state comes from `Advance(seconds)` or from a command. Nothing
   reads the system clock except the clock adapter.
5. **Fairness is a requirement.** Anti-frustration rules (HLTH-09 to HLTH-11, TIME-04) have tests like
   any other feature.
6. **Saves are durable.** Saves are versioned and written atomically, and a failed load never destroys a
   save.
