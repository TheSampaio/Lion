# Presentation checklist (spec 09)

These steps check the presentation requirements in a running Debug player. They drive the game through the
Lion MCP server, so any agent with `lion_run` and `lion_game` can repeat them. Coordinates are in game
pixels, and `Hearthling.App` fields are read with `observe.entities` set to
`{"component": "Hearthling.App", "fields": true}`.

The automation path cannot set environment variables, so the player saves to `%APPDATA%\Hearthling`. Note
whether that folder exists first. Stop the session, then delete the folder if the run created it.

| Step | Action | Expect | Requirements |
| --- | --- | --- | --- |
| 1 | `lion_run` with no save | `Screen` is `Create`. The toast names the daily allowance and `Coins` is 180. | UI-01, ECON-04 |
| 2 | Tap `Right`, click the Playful trait (260, 190) and the Social trait (385, 98), then tap `Enter` | `Screen` is `Home` and `Stage` is `Egg`. A Snoutling egg shows a countdown. | UI-02, UI-06, PET-01 |
| 3 | Tap `F9` | `Stage` is `Baby`. The toast says the pet hatched. | UI-09, LIFE-01 |
| 4 | Tap `F10` | `Stage` is `Child`. `Signal` is `FoodBowlEmpty` and the home screen shows "Begging at an empty bowl". | AUTO-05, UI-02 |
| 5 | Tap `W`, then `F`, then click the first option (−150, −3) | The bowls fill. A feed picker lists the food, and hunger rises. | UI-03, UI-04, ITEM-04 |
| 6 | Tap `1` and click BUY on the first row (450, 170) | `Coins` drops by the price. | ECON-02 |
| 7 | Tap `5`, click PLAY for Treat Catch (360, 140), hold Left and Right for 45 seconds | `Screen` returns to `Games` and the coins rise by the score. | GAME-02, GAME-03 |
| 8 | Tap `5`, click PLAY for Memory Pairs (360, 50), click two cards | The cards flip and show their symbols. | GAME-04 |
| 9 | Tap `Escape`, then `F10` twice | `Signal` is `Collapse`. A red countdown shows and the pet is pale. | HLTH-09, UI-06 |
| 10 | Tap `4`, then `E` | `Health` is 30 and the coins are unchanged, because the first emergency is free. | HLTH-10 |
| 11 | Tap `Escape`, then `F10` until `Screen` is `Memorial` | The memorial lists the pet with the cause "neglect". | HLTH-11, LIFE-06 |
| 12 | Tap `Enter`, then `Right` twice, then `Enter` | The new egg is generation 2, with half the coins. | LIFE-07 |
| 13 | Tap `F9`, buy a Wool Scarf from the Clothing tab, tap `3`, click WEAR | The scarf draws on the pet's neck. | ITEM-07, UI-06 |
| 14 | Stop the session. Move `SavedUtc` in `save.json` 3 hours back, then `lion_run` | "While you were away" shows 3 h passed, and the pet clock moved 3 hours on. | TIME-03, UI-07 |
| 15 | `lion_export`, then run the export with `HEARTHLING_SAVE_DIR` set | The player starts and closes with exit code 0. It writes the save and backup in that folder and leaves `%APPDATA%` untouched. | SAVE-01, SAVE-05, UI-09 |
