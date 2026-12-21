# Vector Wing

Dawn Belt Interception. A belt escort collects armament cells and clears three scroll segments, each ending with a core encounter.

WASD or arrows steer, hold Space to fire, and X equips the current module. P or Escape pauses and M toggles audio.

Open this directory as a C# project in Mane and choose **Compile**, then **Play**.

From the repository root, run `Scripts/VerifyArcadeTierThree.ps1 -Game 25`. Check cell collection, equipping a module, repeated firing and independent offsets in both parallax layers. The verifier captures the Release framebuffer and checks the Shipping export.

See the [game design document](GDD.md) for mechanics and progression. Regenerate the artwork and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 25`.
