# Palace Escape

The Hourglass Fortress. A courier crosses three sandstone galleries before the fortress hourglass empties.

A/D runs, Space leaps, W climbs a grabbed ledge, X strikes and S guards or drops from a ledge. P or Escape pauses, and M toggles audio.

Open this directory in Mane, choose **Compile** and then **Play**.

Run `Scripts/VerifyArcadeTierFour.ps1 -Game 34` from the repository root. Exercise movement, a strike, a jump, atlas frame advancement and active trap cycles. The verifier captures the Release framebuffer and checks the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 34`.
