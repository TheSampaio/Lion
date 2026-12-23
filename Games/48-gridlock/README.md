# Gridlock

Tideline Dispatch. An open city courier game with streamed districts, traffic and response units.

WASD walks or steers, E boards or exits the cart, Space brakes, and F delivers close to the amber depot. P or Escape pauses, and M toggles audio.

Open this project in Mane, choose **Compile**, then choose **Play**.

Run `Scripts/VerifyArcadeTierFive.ps1 -Game 48` at the repository root. Board a cart, stream and evict districts, complete the first delivery, and observe a speeding response. The check also captures the player framebuffer and verifies the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 48`.
