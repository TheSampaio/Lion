# Walkers

Beacon Ridge Rescue. Guide a stream of survey crew members across four ridges by assigning limited tools.

1–5 select Dig, Bridge, Block, Float or Climb. Click a walker to assign the tool. Tab also selects a walker and Space assigns. Q toggles fast time. N advances once the rescue quota is met. P or Escape pauses, and M toggles audio.

Open this directory in Mane, choose **Compile** and then **Play**.

Run `Scripts/VerifyArcadeTierFour.ps1 -Game 36` from the repository root. Assign Dig and Bridge to the first walker, confirm both pixel edits, and verify that speed-up advances the crew stream. The verifier captures the Release framebuffer and checks the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 36`.
