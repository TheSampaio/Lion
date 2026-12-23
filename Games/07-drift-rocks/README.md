# Drift Rocks

Clear three mining sectors by breaking the ore into smaller pieces and removing the survey saucer. Cross an edge to enter from the other side.

- **A/D or Left/Right** turns. **W/Up** thrusts. **Space** fires.
- **X** jumps. The destination must be clear and the drive must be charged.
- **P/Escape** pauses. **M** toggles audio.

Open in Mane, compile, then play. Run `Scripts/VerifyArcade.ps1 -Game 7` to compile, export and test. The project uses a native dynamic ship, circle casts for projectiles and jump clearance, and native entity creation and destruction for split ore. Geometric assets and the synth loop come from `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 7`. See the [GDD](GDD.md).
