# Shard Breaker

An original three-bank mineral salvage challenge. Survey has five cells and a slower opening serve.
Deep Cut has three and a faster serve. Cracking the outer faces exposes the seam behind them.

- **A / D** or **Left / Right** moves the skiff. **Enter / Space** launches the sphere.
- **P / Escape** pauses. **M** toggles audio. The pause card offers a fresh circuit.
- A grazing return opens the angle. Clearing a bank restores a cell up to the mode maximum.

Open this folder in Mane, choose **Compile**, then **Play**. Run `Scripts/VerifyArcade.ps1 -Game 2`
from the repository root to export and verify the packaged Windows player.
`Scripts/Arcade/PrepareArcadeGame.ps1 -Game 2` generates the original visuals and synthesized audio.
The glyph atlas is Lion's repository-owned Arcade font.

Like the native Brickout demo, Lion simulates the rails, paddle and ball. Here a managed behaviour
authors three compact mineral banks and consumes native begin/end contacts, destroys depleted
mineral entities through the deferred scene path, and plays one-shot cues. See the [design](GDD.md).
