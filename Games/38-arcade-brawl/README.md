# Arcade Brawl

Night Market Ring. Two night market contenders fight a best-of-three match in an original arena.

P1 uses WASD and F/G/H for jab, sweep and heavy. P2 uses arrows and J/K/L. Hold away to guard. Press down, down-forward, then forward and an attack for a burst. P or Escape pauses, and M toggles audio.

Open this directory in Mane, choose **Compile** and then **Play**.

Run `Scripts/VerifyArcadeTierFour.ps1 -Game 38` from the repository root. Play into the first round, register a hit and have the fixed-step buffer recognize a quarter-circle. The verifier captures the Release framebuffer and checks the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 38`.
