# Paddle Duel

A magnetic rail-court duel built in C# on Lion 0.55.1. First to eleven wins. Play against a CPU
opponent at either pace or share one keyboard.

- **W / S** moves the left pilot. **Up / Down** moves the right pilot in local play.
- **Arrow keys / Enter** select a mode. **P / Escape** pauses. **M** toggles audio for the session.
- An edge hit opens an angle. Each successful return quickens the puck.

Open the project folder in Mane, choose **Compile**, then **Play**. From the repository root,
`Scripts/VerifyArcade.ps1 -Game 1` builds and exports the game, exercises the packaged Windows
player, and writes screenshots and metrics under `Build/Verification/Arcade`.
The original markings, sprites and synth score come from `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 1`.
The glyph atlas is Lion's repository-owned Arcade font.

This game exercises named split input, kinematic movement against a dynamic circle, restitution,
native collision callbacks, bitmap text, scene pause and restart. See the [design](GDD.md).
