# Dig World

The Aurora Quarry. A side-view sandbox with a procedural 4,096-column world, crafting and three beacon bosses.

A/D runs, Space jumps, X or left click mines, B or right click builds, V places a torch, Tab opens recipes, R changes recipe, C crafts, Z attacks, E calls a beacon and F saves. P or Escape pauses, and M toggles audio.

Open this project in Mane, choose **Compile**, then choose **Play**.

Run `Scripts/VerifyArcadeTierFive.ps1 -Game 50` at the repository root. Mine, craft and place a torch, stream across a chunk boundary, save sparse edits and resume them. The check also captures the player framebuffer and verifies the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 50`.
