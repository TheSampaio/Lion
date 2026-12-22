# Cave Diver

The Agate Undercurrent. A procedural platforming expedition through four grottoes with physical supply pods.

A/D runs, Space jumps, X picks up or tosses a pod, F buys supplies at the counter and E enters an exit. Ledger Seed replays the last recorded seed. P or Escape pauses, and M toggles audio.

Open this project in Mane, choose **Compile**, then choose **Play**.

Run `Scripts/VerifyArcadeTierFive.ps1 -Game 49` at the repository root. Gather treasure, buy a kit, pick up and throw a pod and jump in a generated cave. The check also captures the player framebuffer and verifies the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 49`.
