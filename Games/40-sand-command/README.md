# Sand Command

Amber Basin Operations. Harvest silicate, grow a small army and breach an opposing depot in three basins.

Drag with the left mouse button to select, right-click to order movement and A selects the army. B places a turret, R places a yard, T trains a scout, Y trains a hauler and H toggles mining. P or Escape pauses, and M toggles audio.

Open this directory in Mane, choose **Compile** and then **Play**.

Run `Scripts/VerifyArcadeTierFour.ps1 -Game 40` from the repository root. Observe a deposit from harvesting, drag-select several units, order them through the terrain, build a turret, train a scout and confirm fog discovery. The verifier captures the Release framebuffer and checks the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 40`.
