# 07 Time, weather and saving

Source data: `Weather.json`, `Balance.json`. Code: `Sim/Simulation.cs`, `Sim/SaveStore.cs`,
`Game/App.cs`.

| ID | Requirement |
| --- | --- |
| TIME-01 | Pet time shall advance by real elapsed time × pace (Gentle 0.5, Normal 1, Brisk 2) × the `HEARTHLING_TIME_SCALE` override (default 1). |
| TIME-02 | `Advance` shall process at most 60 pet seconds per step. Hourly events (illness roll, care sample) and daily events (weather, work reset) shall fire exactly once per pet hour or day boundary crossed, however the time is split into calls. |
| TIME-03 | When a save is loaded, the time since it was written shall be simulated as offline time. A negative interval counts as 0, and an interval over 30 days counts as 30 days. The catch-up shall produce an away summary of meals, drinks, accidents, illnesses started, toys broken and current signals. |
| TIME-04 | Offline catch-up shall apply the unseen-collapse rule (HLTH-11). |
| TIME-05 | The pet clock shall start at the local time of day when the pet is created. At each pet midnight, the weather shall be rolled from `Weather.json`. |
| SAVE-01 | Saves shall be JSON with `schemaVersion`. They are written to a temporary file and moved over the save, and the previous save is kept as `save.bak`. |
| SAVE-02 | If the save is missing, then loading shall start a new game. If the save is corrupt, then loading shall fall back to the backup. If both are corrupt, then the corrupt file shall be renamed `save.corrupt` and a new game started. |
| SAVE-03 | Saving and then loading shall give an equal state, including the random generator. |
| SAVE-04 | The game shall save after every command, every 60 real seconds, and on quit. |
| SAVE-05 | The save directory shall be `%APPDATA%/Hearthling`, or `HEARTHLING_SAVE_DIR` when that is set. |

## Acceptance

- Advancing 3 pet hours as 1 call or as 10,800 one-second calls gives equal hourly event counts.
