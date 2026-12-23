# Fireline

Railbridge Evacuation. Two rescue couriers cross guarded railways and a lift shaft to reach the evacuation relay.

P1 uses WASD to move and aim, Z jumps and Space fires. P2 uses arrows, Right Shift and Enter. Vertical and horizontal inputs combine into eight-way aim. P or Escape pauses, and M toggles audio.

Open this directory in Mane, choose **Compile** and then **Play**.

Run `Scripts/VerifyArcadeTierFour.ps1 -Game 31` from the repository root. Collect a fan module, fire diagonally and jump while the projectile pool is active. The verifier captures the Release framebuffer and checks the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 31`.
