# Rockfall

Amethyst Pressure Shaft. A miner explores four pressurized caves and needs enough crystals to unlock the extraction gate before oxygen expires.

WASD or arrows move and cut dirt. Push a stopped boulder horizontally into an empty neighboring cell. P or Escape pauses and M toggles audio.

Open this directory as a C# project in Mane and choose **Compile**, then **Play**.

From the repository root, run `Scripts/VerifyArcadeTierThree.ps1 -Game 22`. Check a crystal pickup, a cut dirt cell and multiple deterministic object falls in the same run. The verifier captures the Release framebuffer and checks the Shipping export.

See the [game design document](GDD.md) for mechanics and progression. Regenerate the artwork and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 22`.
