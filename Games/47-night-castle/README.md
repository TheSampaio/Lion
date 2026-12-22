# Night Castle

The Sable Carillon. A 20-room action RPG with a branching castle map, six relics and experience levels.

A/D moves, Space jumps, X swings the edge, C uses the Tide Lantern, Tab shows the map, I opens gear, and F saves in shrine rooms. Up and down operate lifts, and Enter equips from the gear menu. P or Escape pauses, and M toggles audio.

Open this project in Mane, choose **Compile**, then choose **Play**.

Run `Scripts/VerifyArcadeTierFive.ps1 -Game 47` at the repository root. Collect and equip the first relic, strike, save, stream to the second room and resume the shrine save. The check also captures the player framebuffer and verifies the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 47`.
