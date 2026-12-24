# Hearthling tasks and traceability

Each requirement maps to the code that meets it and the evidence that proves it. Headless tests run with
`dotnet run --project Games/Hearthling/Tests`. The runner names every requirement whose tests all pass.
Presentation steps are in `Tests/UiChecklist.md`.

Status on 2026-12-24: 59 of 59 headless tests pass, proving 80 requirements. The checklist passed in full
in a Debug player, and the Shipping export ran.

| Area | Requirements | Code | Evidence | Status |
| --- | --- | --- | --- | --- |
| Pet creation | PET-01 to PET-07 | `Sim/Simulation.Life.cs` | `PetTests` | Done |
| Needs and mood | NEED-01 to NEED-09 | `Sim/Simulation.cs` | `NeedTests` | Done |
| Health and death | HLTH-01 to HLTH-14 | `Sim/Simulation.Health.cs`, `Sim/Simulation.Life.cs` | `HealthTests` | Done |
| Life cycle | LIFE-01 to LIFE-08 | `Sim/Simulation.Life.cs` | `LifeTests`, including a full 60-day life | Done |
| Autonomy and commands | AUTO-01 to AUTO-13 | `Sim/Simulation.Autonomy.cs` | `AutonomyTests`, including two days alone | Done |
| Economy and items | ECON-01 to ECON-06, ITEM-01 to ITEM-09 | `Sim/Simulation.Economy.cs`, `Sim/Simulation.Autonomy.cs` | `EconomyTests` | Done |
| Time and weather | TIME-01 to TIME-05 | `Sim/Simulation.cs`, `Game/App.cs` | `TimeTests`, `HealthTests`, checklist step 14 | Done |
| Saving | SAVE-01 to SAVE-03, SAVE-05 | `Sim/SaveStore.cs` | `SaveTests`, checklist step 15 | Done |
| Saving | SAVE-04 | `Game/App.cs` (`Act`, 60-second timer, `OnDestroy`) | Checklist steps 14 and 15: the save is current after a quit | Done |
| Minigames | GAME-01 to GAME-05 | `Sim/Minigames.cs`, `Game/GameScreens.cs` | `MinigameTests`, `LifeTests`, checklist steps 7 and 8 | Done |
| Presentation | UI-01 to UI-09 | `Assets/Scripts/Game` | Checklist steps 1 to 15, with screenshots | Done |

## Next tasks

These are open. Each needs a specification change first.

1. Final art and audio: replace `PetView` shapes and `Ui` boxes with sprites. `Sim` is unaffected.
2. Pointer drag-and-drop feeding and petting with touch-sized targets, for a phone layout.
3. Operating-system notifications for signals while the game is closed.
4. More minigames through spec 08 (a rhythm game, a hop course).
5. Accessibility: remappable keys through `Input.SaveBindings`, and text-size settings.
