# Pulse Ship

Mercury Trench Siege. A gunship fights three layered trench hosts using a shield pod and a held pulse charge.

WASD or arrows steer. Hold Space to charge and release to fire. X detaches or redocks the shield pod. P or Escape pauses, and M toggles audio.

Open this directory in Mane, choose **Compile** and then **Play**.

Run `Scripts/VerifyArcadeTierFour.ps1 -Game 32` from the repository root. The check releases two charged pulses, detaches the shield pod, and strikes a lobe through a native sweep. It captures the Release framebuffer and checks the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 32`.
