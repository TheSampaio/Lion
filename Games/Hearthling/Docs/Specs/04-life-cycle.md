# 04 Life cycle, care and generations

Source data: `Stages.json`, `Balance.json`. Code: `Sim/Simulation.Life.cs`.

| ID | Requirement |
| --- | --- |
| LIFE-01 | The pet shall pass through Egg, Baby, Child, Teen, Adult and Elder. The stages start at 15 pet minutes (Baby), 1 pet day (Child), 4 (Teen) and 8 (Adult). Elder starts at 0.75 × the effective lifespan, but never sooner than 1 day after Adult. |
| LIFE-02 | Each stage shall apply the need, illness-risk and moodlet multipliers from `Stages.json`. |
| LIFE-03 | Once per pet hour after hatching, the care score shall take in the sample (mood + health) / 2 as a running mean. |
| LIFE-04 | When the pet becomes an Adult, its form shall be Radiant if care is 75 or more, Plain if care is 45 or more, and Scruffy otherwise. The form's mood modifier is +10, 0 or −10. |
| LIFE-05 | Minigames shall require Child or later. Work shall require Adult or Elder. |
| LIFE-06 | When the pet dies, the simulation shall add a memorial entry with name, species, form, age, cause, care score and generation. |
| LIFE-07 | When a new generation starts, half the coins (rounded down, never negative) and every owned house, furniture, clothing and inventory item shall carry over. The generation number shall rise by one. Debt shall be cleared. |
| LIFE-08 | A stage change shall raise an event and give a "Grew up" moodlet. |

## Acceptance

- A well-cared-for simulated life reaches every stage in order and ends with cause Old age.
