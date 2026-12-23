# Crypt Delvers

Lantern Order Expedition. Parties of up to four use lantern bolts to close spawning altars and descend through three sealed vaults.

P1 WASD/Space, P2 arrows/Enter, P3 IJKL/U, P4 TFGH/Y. The final key in each set casts in the current facing direction. P or Escape pauses and M toggles audio.

Open this directory as a C# project in Mane and choose **Compile**, then **Play**.

From the repository root, run `Scripts/VerifyArcadeTierThree.ps1 -Game 24`. The verifier checks the shared camera, spawning altars, the key gate, and all four casts in local multiplayer. It captures the Release framebuffer and checks the Shipping export.

See the [game design document](GDD.md) for mechanics and progression. Regenerate the artwork and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 24`.
