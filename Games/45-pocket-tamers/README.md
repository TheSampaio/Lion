# Pocket Tamers

Reedbank Field Guide. A collection RPG with six marsh habitats and 32 original species defined in JSON.

WASD walks, Q changes lead, Tab opens the guide, F saves, X exports the lead to an exchange card and I imports a card. In an encounter 1 pulses, 2 rests, 3 tames a weakened species and 4 flees. P or Escape pauses, and M toggles audio.

Open this project in Mane, choose **Compile**, then choose **Play**.

Run `Scripts/VerifyArcadeTierFive.ps1 -Game 45` at the repository root. Enter a wild battle, weaken and tame the specimen, export a card, and resume the saved guide. The check also captures the player framebuffer and verifies the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 45`.
