# 08 Minigames

Code: `Sim/Minigames.cs` (rules), `Game/GameScreens.cs` (presentation).

| ID | Requirement |
| --- | --- |
| GAME-01 | A minigame shall start only for a Child or older that is not away, not sprained, not asleep and has energy 20 or more. Otherwise starting is refused with a reason. |
| GAME-02 | When a round ends, the player shall get its coins, the pet shall get fun +25, social +10 and energy −10, and the game's best score shall update. |
| GAME-03 | Treat Catch shall last 45 seconds. Every 0.6 seconds it drops a treat (90%, 1 coin), a golden treat (10% of treats, 5 coins) or a pebble (25% of drops). Catching a pebble is a strike. The third strike ends the round. The catcher moves at 520 px/s within ±560 px. |
| GAME-04 | Memory Pairs shall deal 6 pairs into a 4 × 3 grid using the seeded generator. A flipped pair that matches stays face up. A mismatch turns back down after 0.8 seconds. The round ends when every pair is found or after 60 seconds. It pays 4 coins per pair plus floor(remaining seconds / 5). |
| GAME-05 | Minigame rules shall be pure and deterministic given a seed and inputs. |

## Acceptance

- A scripted Treat Catch that catches everything and avoids pebbles pays the sum of the treat values.
- A Memory Pairs round solved in 30 seconds pays 24 + 6 coins.
