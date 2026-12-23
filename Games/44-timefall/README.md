# Timefall

The Four Meridians. Three keepers travel through four hours of a broken clock and choose what to carry into the next dawn.

WASD walks, E advances dialogue, and 1/2 preserves or rewrites an hour when prompted. In combat, 1 strikes, 2 spends ether on Chime, 3 braces and 4 casts Triad at two links. P or Escape pauses, and M toggles audio.

Open this project in Mane, choose **Compile**, then choose **Play**.

Run `Scripts/VerifyArcadeTierFive.ps1 -Game 44` at the repository root. Complete a dialogue choice, trigger an encounter on foot, link a Triad and return to exploration after defeating the echo. The check also captures the player framebuffer and verifies the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 44`.
