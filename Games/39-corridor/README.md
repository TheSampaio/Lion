# Corridor

Penumbral Archive Lab. Explore a first-person archive across three sectors, recover passes and reach the secure exit.

WASD moves and strafes, Left/Right turns, E opens doors, Space fires, Shift sprints and Tab toggles the map. P or Escape pauses, and M toggles audio.

Open this directory in Mane, choose **Compile** and then **Play**.

Run `Scripts/VerifyArcadeTierFour.ps1 -Game 39` from the repository root. Pick up cells, open and cross the first gate, fire the emitter, and confirm that the first-person columns update. The verifier captures the Release framebuffer and checks the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 39`.
