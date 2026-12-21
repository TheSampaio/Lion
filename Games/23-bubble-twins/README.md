# Bubble Twins

Tideglass Observatory. Two tide keepers clear a tower by capturing drifting creatures in bubbles and harvesting the pearls inside.

P1 uses A/D, W and Space for movement, jump and bubble. P2 uses Left/Right, Up and Enter in Local Twins. P or Escape pauses and M toggles audio.

Open this directory as a C# project in Mane and choose **Compile**, then **Play**.

From the repository root, run `Scripts/VerifyArcadeTierThree.ps1 -Game 23`. The verifier checks jumping, trapping and popping both driftlings, and the transition into Room 002. It captures the Release framebuffer and checks the Shipping export.

See the [game design document](GDD.md) for mechanics and progression. Regenerate the artwork and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 23`.
