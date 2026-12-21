# Hole Runner

Sunwell Salvage. A salvage runner enters layered mines to recover solar ingots before the toll wardens close in.

WASD or arrows climb and move. Q and E cut the soft brick diagonally below each side. In Workshop, 1–5 select air, brick, ladder, rope, or ingot, Space paints, F saves, and Tab toggles play-testing. P or Escape pauses and M toggles audio.

Open this directory as a C# project in Mane and choose **Compile**, then **Play**.

From the repository root, run `Scripts/VerifyArcadeTierThree.ps1 -Game 21`. Dig and collect in the first mine, wait for a refill, then paint and save a custom level and enter its play-test mode. The verifier captures the Release framebuffer and checks the Shipping export.

See the [game design document](GDD.md) for mechanics and progression. Regenerate the artwork and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 21`.
