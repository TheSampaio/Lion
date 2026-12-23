# Shrine Quest

Keeper of the Monsoon Shrines. A pilgrim crosses a twelve-room floodplain and subterranean shrine to recover its heart.

WASD or arrows move, Space swings the blade, and F saves. Continue Journey restores the last local save. P or Escape pauses and M toggles audio.

Open this directory as a C# project in Mane and choose **Compile**, then **Play**.

From the repository root, run `Scripts/VerifyArcadeTierThree.ps1 -Game 28`. Check the first relic pickup, a room crossing, a saved profile and the Continue Journey restoring the same run. The verifier captures the Release framebuffer and checks the Shipping export.

See the [game design document](GDD.md) for mechanics and progression. Regenerate the artwork and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 28`.
