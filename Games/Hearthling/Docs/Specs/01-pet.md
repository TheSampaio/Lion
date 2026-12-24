# 01 Pet creation

Source data: `Assets/Data/Species.json`, `Assets/Data/Traits.json`, `Assets/Data/Items.json`.
Code: `Sim/Simulation.Life.cs`.

| ID | Requirement |
| --- | --- |
| PET-01 | The simulation shall offer the species defined in `Species.json` (five at launch). If a creation request names an unknown species, then the factory shall reject it with a reason. |
| PET-02 | The factory shall accept a name of 1 to 12 characters drawn from letters, digits and spaces, after trimming. If the name is invalid, then the factory shall reject it. The random name generator shall only produce valid names. |
| PET-03 | The factory shall accept coat 0–7, pattern 0–3, eyes 0–5 and build 0–2, and reject values out of range. |
| PET-04 | The factory shall accept at most three distinct traits from `Traits.json`. If two chosen traits oppose each other, or a trait is unknown, then the factory shall reject the request. |
| PET-05 | When a pet is created, it shall be an Egg at age 0, with every need at 100, health 100 and its species' ideal weight. |
| PET-06 | When the egg hatches, the pet shall get two liked foods and one disliked food. These are distinct Food items, chosen from the seeded random generator and weighted toward the species' favourite foods. |
| PET-07 | When a pet is created, its base lifespan shall be the species lifespan times a seeded factor in [0.9, 1.1]. |

## Acceptance

- Creating each species with valid input succeeds. Every rejected case returns `CreateResult.Error`
  and creates no state.
- Two factories with the same seed and input produce identical pets.
