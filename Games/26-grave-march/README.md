# Grave March

Vigil of the Last Lantern. An armored courier crosses three cemetery marches to relight the gates and defeat their wardens.

A/D or Left/Right move, Space commits a jump, and X throws the current relic. P or Escape pauses and M toggles audio.

Open this directory as a C# project in Mane and choose **Compile**, then **Play**.

From the repository root, run `Scripts/VerifyArcadeTierThree.ps1 -Game 26`. Check a weapon pickup, repeated throws and a committed jump during travel. The verifier captures the Release framebuffer and checks the Shipping export.

See the [game design document](GDD.md) for mechanics and progression. Regenerate the artwork and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 26`.
