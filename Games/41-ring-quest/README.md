# Ring Quest

The Lantern Roots. A real-time party RPG about three wardens carrying seeds through four gardens.

WASD moves, Space strikes, Q changes leader, E talks, Tab opens the ring, the direction keys select a command and Enter casts it. P or Escape pauses, and M toggles audio.

Open this project in Mane, choose **Compile**, then choose **Play**.

Run `Scripts/VerifyArcadeTierFive.ps1 -Game 41` at the repository root. Speak with the gardener, collect a seed, land an attack and cast through the radial menu. The check also captures the player framebuffer and verifies the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 41`.
