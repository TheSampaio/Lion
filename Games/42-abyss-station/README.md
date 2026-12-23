# Abyss Station

Abyssal Resonance. An exploratory platform adventure spanning 24 connected native scenes.

A/D moves, Space jumps, X fires after the Pulse Driver, C dashes after Phase Skate, W/S enters lifts, Tab maps, and F saves in recovery bays. P or Escape pauses, and M toggles audio.

Open this project in Mane, choose **Compile**, then choose **Play**.

Run `Scripts/VerifyArcadeTierFive.ps1 -Game 42` at the repository root. Collect Lift Coil, save, stream into another bay with the module intact, open the chart, and resume the checkpoint. The check also captures the player framebuffer and verifies the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 42`.
