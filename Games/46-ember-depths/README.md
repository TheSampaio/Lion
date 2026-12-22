# Ember Depths

The Cinder Market. An isometric loot RPG with a merchant town and four generated vaults.

WASD changes grid cells, Space cuts, E buys or enters a nearby gate, X uses a tonic, and Tab opens equipment. Q selects an item and Enter equips it. P or Escape pauses, and M toggles audio.

Open this project in Mane, choose **Compile**, then choose **Play**.

Run `Scripts/VerifyArcadeTierFive.ps1 -Game 46` at the repository root. Enter a vault, collect and equip a relic, and exercise the melee loop. The check also captures the player framebuffer and verifies the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 46`.
