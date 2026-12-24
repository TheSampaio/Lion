# 02 Needs, mood, moodlets and weight

Source data: `Species.json` (need multipliers), `Traits.json`, `Stages.json`, `Illnesses.json`,
`Weather.json`, `Houses.json`, `Items.json`. Code: `Sim/Simulation.cs`.

| ID | Requirement |
| --- | --- |
| NEED-01 | The pet shall have eight needs (hunger, thirst, energy, hygiene, bladder, fun, social, comfort), each clamped to [0, 100]. |
| NEED-02 | While awake, each need except comfort shall drop by base rate × species × traits × stage × illness × weather multipliers per pet hour. |
| NEED-03 | While asleep, hunger, thirst, bladder, fun and social shall drop at half rate. Energy shall rise by 14 × the bed's rest quality per hour, where floor sleep has quality 0.6. Hygiene keeps its awake rate. |
| NEED-04 | Comfort shall move toward its target at 10 points per hour. The target is house comfort + placed furniture comfort + clothing fit to the weather + the weather modifier + the illness comfort modifier, clamped to [0, 100]. |
| NEED-05 | While the pet is an Egg, no need, health or weight value shall change. |
| NEED-06 | Mood shall be the weighted mean of the needs, plus the sum of active moodlets, plus the adult-form modifier, minus 10 while ill, clamped to [0, 100]. Its band shall be Elated at 80 or more, Happy at 60, Fine at 40, Sad at 20, and Miserable below 20. |
| NEED-07 | Moodlets shall have an id, a value and a remaining time. Adding a moodlet with an active id shall refresh its time, not stack it. The Sensitive trait shall scale moodlet values by 1.5, the Teen stage by 1.2, and the Elder stage by 0.8. A moodlet shall expire when its time runs out. |
| NEED-08 | The simulation shall keep condition moodlets for as long as their condition holds: Dirty fur (hygiene under 25, except Sloppy pets), Messy home (Neat pets with mess in the house), Hungry (hunger under 20), Lonely (social under 20) and Cosy (comfort over 80). |
| NEED-09 | Weight shall rise by each food's weight value and fall by 0.002 per point of energy spent. The pet's weight class against its species ideal shall be Underweight below 0.85, Overweight above 1.2 and Obese above 1.4. Overweight and Obese pets shall lose energy 1.2 times as fast. |

## Acceptance

- Advancing a fresh adult Puffkin by 1 hour with no activity lowers hunger by 9 ± 0.01.
- After 1 hour asleep in the starter bed, energy rises by 14 × that bed's quality.
- A moodlet added twice shows one entry with the refreshed time.
