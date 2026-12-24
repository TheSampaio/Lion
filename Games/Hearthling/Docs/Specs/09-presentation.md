# 09 Presentation (placeholder art)

Code: `Assets/Scripts/Game`. These requirements are checked by playing a development player through
the Lion MCP server (`lion_run`, `lion_game`) with the steps in `Tests/UiChecklist.md`, and by inspecting
its screenshots.

| ID | Requirement |
| --- | --- |
| UI-01 | The game shall provide the screens of GDD section 10 and navigate between them with buttons and keys. |
| UI-02 | The home screen shall show bars for the eight needs, mood and health. It also shows coins, age, stage, form, weather, the pet clock, the current activity, the strongest signal and any collapse countdown. |
| UI-03 | Every player action shall be a button. An unavailable action shall show why when pressed. Results and refusals appear in a toast line. |
| UI-04 | Home actions shall have keyboard shortcuts: F feed, D drink, P pet, G play, B bathe, C clean, S sleep/wake, M medicine, W fill bowls. Navigation keys: 1 shop, 2 items, 3 wardrobe, 4 vet, 5 games, 6 status, 7 settings, Escape back. |
| UI-05 | Displayed text shall be limited to the bitmap font's characters. Unsupported characters are replaced. |
| UI-06 | The placeholder pet shall be built from shapes. Species sets the silhouette, appearance sets colours, pattern and size, stage sets the scale, and equipped clothing draws in its slot. It closes its eyes asleep, turns pale when ill and walks to the furniture it uses. |
| UI-07 | After an offline catch-up of more than 5 pet minutes, the away summary shall show once. |
| UI-08 | The script behaviour shall expose live fields for automation: `Screen`, `Stage`, `Coins`, `Mood`, `Health`, `Activity`, `Signal` and `Toast`. |
| UI-09 | Development players shall offer F9 (one pet hour) and F10 (one pet day) to reach later life stages while testing. Shipping players shall not contain them. |
