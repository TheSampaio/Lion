# 05 Autonomy and commands

Source data: `Activities.json`, `Items.json` (furniture advertisements), `Traits.json` (preferences).
Code: `Sim/Simulation.Autonomy.cs`.

| ID | Requirement |
| --- | --- |
| AUTO-01 | When the pet has no activity and no queued command, it shall choose an autonomous activity from those currently advertised. |
| AUTO-02 | An activity's score shall be the sum over its advertised refills of urgency(need) × refill / 100, times the product of trait and night preferences, plus seeded noise in [0, 0.05]. Urgency is ((100 − need) / 100)². Advertised refills are the activity's `advertise` values when it has them, and its real refills otherwise: an attention-seeking pet hopes for more than it gets. The pet shall pick, weighted by score, among at most three activities that score at least half the best score. |
| AUTO-03 | Advertisements shall depend on the home and need levels. Eat needs food in the bowl and hunger under 70. Drink needs water and thirst under 75. Sleep in a bed and floor naps are offered when energy is under 80 or at night. Play needs a toy with durability left. Relief needs the litter tray. Grooming is offered only to Neat pets with hygiene under 60, and raises it no higher than 60. Wandering, idling and attention-seeking are always offered and refill almost nothing. |
| AUTO-04 | Autonomy shall never buy, fill bowls, bathe, clean, give medicine, visit the vet, dress or take a job. |
| AUTO-05 | The simulation shall raise signals: FoodBowlEmpty (hunger under 40 with an empty bowl), WaterBowlEmpty (thirst under 40 with an empty water bowl), Dirty (hygiene under 25), Unwell (ill), Mess (mess in the house), Bored (fun under 25 and no toy), Lonely (social under 25). |
| AUTO-06 | Between 22:00 and 07:00 pet time, sleep scores shall be multiplied by 3. A sleeping pet wakes when energy is 95 or more outside the night, or at 07:00 when energy is 60 or more. |
| AUTO-07 | If energy reaches 0, then the pet shall fall asleep on the floor at once. |
| AUTO-08 | If bladder reaches 0, then the pet shall have an accident. Mess rises by 1, hygiene drops 20, bladder returns to 100, and it gets the "Embarrassed" moodlet. |
| AUTO-09 | Player commands shall wait in a queue of at most three and run before autonomy. A command may be refused. The chance is 0 at mood 60 or more and rises linearly to 0.5 at mood 0, plus any activity-specific trait refusal. A refusal shall report a reason and remove the command. |
| AUTO-10 | Each use shall lower a toy's durability by one. At 0 the toy breaks, is removed and raises an event. |
| AUTO-11 | A Glutton pet whose hunger is under 60 and who has a Snack in the inventory shall have a "Raid snacks" activity advertised. |
| AUTO-12 | Activity duration and total refill shall come from `Activities.json`. A refill shall be applied in proportion to the activity's progress. Sleep is the exception: it lasts until the wake rule (AUTO-06) ends it. |
| AUTO-13 | While the pet is away at work, autonomy and commands shall be suspended. |

## Acceptance

- With full needs except a thirst of 10, and a stocked water bowl, the pet chooses to drink.
- An empty bowl with a hungry pet raises FoodBowlEmpty, and no Eat activity is chosen.
- Two days alone with a stocked Auto Feeder and Fountain end with the pet alive and health above 50.
