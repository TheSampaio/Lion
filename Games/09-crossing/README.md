# Crossing

Deliver lights to all five moorings on each of two routes. A safe bank separates the road lanes from three fast channels. Reach a moving raft before attempting the next hop.

- **WASD / arrows** hop and repeat while held.
- **P/Escape** pauses. **M** toggles audio.

Open in Mane, compile, then play. Run `Scripts/VerifyArcade.ps1 -Game 9`. The game uses native overlap queries, a trigger sensor at each mooring, moving kinematic rafts and a fixed-step hopping clock. Original art and sound come from `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 9`. See the [GDD](GDD.md).
