# Fuse Grid

Plasma Lab Tournament. Place plasma charges on a destructible lab grid and leave a safe lane before they detonate. The blast reaches along four cardinals, stopping at a wall or the first crate. A charge intersected by a ray detonates in the same simulation update.

**P1 WASD/Space**, **P2 arrows/Enter**, **P3 IJKL/U**, **P4 TFGH/Y**. **P/Escape** pauses and **M** toggles audio.

Open this folder in Mane, compile, then play. Run `Scripts/VerifyArcadeTierTwo.ps1 -Game 20` from the repository root to drive the Release player and create the Shipping export. This game exercises same-step chain queue, mutable cover, deferred entity removal and four separate local inputs.

See the [GDD](GDD.md). Regenerate the geometric artwork and synth audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 20`.
