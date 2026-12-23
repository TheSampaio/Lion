# Girder Climb

Skyhook Foundry. Climb the foundry to its beacon. Multiple ladders connect sloping decks. Jump through a one-way girder from below and land on its slope from above. Flywheels roll from the upper level, falling to a lower deck when they reach an edge.

Use **A/D or Left/Right** to move, **W/S or Up/Down** on ladders and **Space** to jump. **P/Escape** pauses and **M** toggles audio.

Open this folder in Mane, compile, then play. Run `Scripts/VerifyArcadeTierTwo.ps1 -Game 14` from the repository root to drive the Release player and create the Shipping export. This game exercises slopes, reusable descending foot sweeps, ladder controller state and moving hazards.

See the [GDD](GDD.md). Regenerate the geometric artwork and synth audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 14`.
