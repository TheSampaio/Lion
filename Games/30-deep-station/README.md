# Deep Station

Pelagic Orbital Reactor. A surveyor searches an interconnected twelve-bay station for three systems to access its reactor core.

A/D or Left/Right move, Space jumps, W/S enter lifts, X fires after finding the pulse gear, F saves in recovery rooms, and Tab opens the chart. P or Escape pauses and M toggles audio.

Open this directory as a C# project in Mane and choose **Compile**, then **Play**.

From the repository root, run `Scripts/VerifyArcadeTierThree.ps1 -Game 30`. Check the first system, save in the recovery bay, enter another bay, open the chart and restore the saved state from the menu. The verifier captures the Release framebuffer and checks the Shipping export.

See the [game design document](GDD.md) for mechanics and progression. Regenerate the artwork and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 30`.
