# Night Hunter

The Vesper Carillon. A chain-wielding hunter climbs three belfries and breaks their bell wardens.

A/D or Left/Right walk, W/S climb stairs, Space jumps, X lashes the chain, and C throws a returning crescent. P or Escape pauses and M toggles audio.

Open this directory as a C# project in Mane and choose **Compile**, then **Play**.

From the repository root, run `Scripts/VerifyArcadeTierThree.ps1 -Game 29`. Check atlas frame advancement, strike timing against a live shade and the secondary weapon path. The verifier captures the Release framebuffer and checks the Shipping export.

See the [game design document](GDD.md) for mechanics and progression. Regenerate the artwork and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 29`.
