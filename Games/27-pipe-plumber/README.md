# Pipe Plumber

Verdant Pressure Works. A pressure technician crosses three side-scrolling aqueduct courses to restore their water relay towers.

A/D or Left/Right run, Space jumps and Left Shift sprints. Releasing jump early shortens the arc. P or Escape pauses and M toggles audio.

Open this directory as a C# project in Mane and choose **Compile**, then **Play**.

From the repository root, run `Scripts/VerifyArcadeTierThree.ps1 -Game 27`. Verify merged colliders are present, motion crosses the first regulator and the technician can leave the ground using normal input. The verifier captures the Release framebuffer and checks the Shipping export.

See the [game design document](GDD.md) for mechanics and progression. Regenerate the artwork and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 27`.
