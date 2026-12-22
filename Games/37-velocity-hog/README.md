# Velocity Hog

Turbine Coast Cup. A turbine boar races three coast relays using slopes, springs and a closed loop.

A/D or arrows run, Space jumps and Z tucks into a fast roll. P or Escape pauses, and M toggles audio.

Open this directory in Mane, choose **Compile** and then **Play**.

Run `Scripts/VerifyArcadeTierFour.ps1 -Game 37` from the repository root. Reach high speed, collect tokens, cross a bank and launch from the first spring. The verifier captures the Release framebuffer and checks the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 37`.
