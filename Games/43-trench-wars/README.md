# Trench Wars

Galeshell Arena. Two toy crews take alternating turns on a deformable ridge.

A/D walks, W/S aims, 1–3 selects a seed pod, bloom shell or burrow orb, held Space charges and releasing launches. Enter passes the turn. P or Escape pauses, and M toggles audio.

Open this project in Mane, choose **Compile**, then choose **Play**.

Run `Scripts/VerifyArcadeTierFive.ps1 -Game 43` at the repository root. Charge and release a pod, carve the pixel mask, and confirm the handoff to the next crew. The check also captures the player framebuffer and verifies the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 43`.
