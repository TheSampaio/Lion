# Burrow

Amber Earthworks. Dig through three strata to expose tunnels. Mites navigate connected carved cells. Hold the pump while facing a mite to inflate it, or remove the soil beneath a quartz block and steer prey into its fall.

Use **WASD or arrows** to carve. Hold **Space** while facing a mite to pump. **P/Escape** pauses and **M** toggles audio.

Open this folder in Mane, compile, then play. Run `Scripts/VerifyArcadeTierTwo.ps1 -Game 16` from the repository root to drive the Release player and create the Shipping export. This game exercises table-driven terrain edits, GridPathfinder on a changing map and falling hazards.

See the [GDD](GDD.md). Regenerate the geometric artwork and synth audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 16`.
