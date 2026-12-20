# Scanner Patrol

Horizon Belt Response. Patrol a wrapping belt. The camera follows the ship while a fixed radar tracks faraway raiders and settlers. Raiders descend toward a settler, carry them upward, then exit near the top of the screen. Shoot the carrier before it escapes and intercept the falling settler.

Use **WASD or arrows** to thrust and **Space** to pulse in the current heading. **P/Escape** pauses and **M** toggles audio.

Open this folder in Mane, compile, then play. Run `Scripts/VerifyArcadeTierTwo.ps1 -Game 19` from the repository root to drive the Release player and create the Shipping export. This game exercises native Camera2D, screen-space HUD parenting, wrapped actor coordinates and radar.

See the [GDD](GDD.md). Regenerate the geometric artwork and synth audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 19`.
