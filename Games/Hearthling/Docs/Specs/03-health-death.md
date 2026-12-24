# 03 Health, illness and death

Source data: `Illnesses.json`, `Items.json` (medicine), `Balance.json`. Code: `Sim/Simulation.Health.cs`.

| ID | Requirement |
| --- | --- |
| HLTH-01 | While every need is above 30 and the pet is not ill, health shall recover 2 points per pet hour, or 1 point while underweight. |
| HLTH-02 | While hunger is 0, health shall drop 5 points per hour. While thirst is 0, it shall drop 5 per hour. While energy is 0, it shall drop 2 per hour. While the pet is obese, it shall drop 0.5 per hour. |
| HLTH-03 | Once per pet hour, a healthy pet shall roll for illness with a chance of `Balance.illnessBaseChance` times its risk multipliers (GDD 2.6). A pet has at most one illness. The illness is picked with weights from each illness's matching causes. |
| HLTH-04 | Each pet hour, an illness's severity shall grow by its growth rate. While its recovery condition holds, a self-healing illness shall instead lose its recovery rate. The condition is sleep for Sniffles, and fun and social both over 60 for Gloom. At severity 0, a self-healing illness ends. At severity 50 or more, an illness shall drain health by severity / 25 per hour. |
| HLTH-05 | While ill, the pet's needs shall use the illness's need multipliers and comfort modifier. |
| HLTH-06 | When the matching medicine is given, the illness shall end and the pet gets the "Feeling better" moodlet. Other medicine shall be consumed with no effect except the message "That medicine does not help". |
| HLTH-07 | If Sniffles reaches severity 100, then it shall become Fever at severity 40. |
| HLTH-08 | The vet shall diagnose for free, which reveals the illness name. Until then the illness shows as "Unwell". Treatment shall cost `Balance.vetTreatmentCost` and end any illness. A vaccine shall cost `Balance.vaccineCost` and halve illness chance for 10 pet days. |
| HLTH-09 | When health reaches 0, the pet shall collapse. A countdown of `Balance.collapseHours` (24) starts and the alert Collapse is raised. |
| HLTH-10 | Emergency care shall end a collapse. It sets health to 30, ends any illness, and raises hunger and thirst to at least 50. The first emergency care in a life is free. Later ones cost `Balance.emergencyCost`, even if that puts the wallet into debt. |
| HLTH-11 | If the collapse countdown ends, the pet shall die with cause Neglect. If the pet is in offline catch-up and the player has not yet seen this collapse, then the countdown shall stop at 6 hours remaining instead. |
| HLTH-12 | When an Elder whose age is at or past its effective lifespan falls asleep, it shall die with cause Old age. If it is already asleep at that moment, it dies at once. |
| HLTH-13 | The effective lifespan shall be the base lifespan × (0.8 + 0.4 × care / 100). |
| HLTH-14 | Under the default balance, a pet that gets no care at all, starting from full needs and health, shall not die before 36 pet hours have passed. |

## Acceptance

- A starved, dehydrated adult collapses, and the countdown is set, at the first moment health is 0.
- An offline catch-up with an unseen collapse never produces a Neglect death.
- Treating Tummy Bug with Cough Syrup consumes the syrup and leaves the illness.
