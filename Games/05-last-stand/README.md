# Last Stand

Protect the relay from three waves of marching drones. Each wave brings fifty-five targets, a
crossing courier bonus and a fresh set of destructible shields. Finish before any drone reaches
the amber defense line.

- **A / D** or **Left / Right** moves the interceptor. Hold **Space** to fire.
- **P / Escape** pauses. **M** toggles audio.
- Cadet gives five hull cells. Vanguard gives three and a denser barrage.

Open in Mane, choose **Compile**, then **Play**. Run `Scripts/VerifyArcade.ps1 -Game 5`.
`Scripts/Arcade/PrepareArcadeGame.ps1 -Game 5` makes the original art and synth score.
The font comes from Lion's repository-owned Arcade atlas.

Formation, shield and projectile storage is reused between frames. Native collider layers,
overlap queries and swept box queries find shielding and enemies, including while the formation
is moving. See the [design](GDD.md).
