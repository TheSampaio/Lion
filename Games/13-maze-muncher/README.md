# Maze Muncher

Lumen Vault Courier. Collect every lumen bead in three vault runs. Four wardens choose routes toward the runner, points ahead of the runner, or their own scatter stations. Overload beads temporarily make the wardens vulnerable and slower.

Use **WASD or arrows** to buffer a turn at the next junction. **P/Escape** pauses and **M** toggles audio.

Open this folder in Mane, compile, then play. Run `Scripts/VerifyArcadeTierTwo.ps1 -Game 13` from the repository root to drive the Release player and create the Shipping export. This game exercises reused GridPathfinder scratch space, timer-driven pursuit, fixed-step grid state.

See the [GDD](GDD.md). Regenerate the geometric artwork and synth audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 13`.
