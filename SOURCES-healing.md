# Where the healing practice numbers come from

Everything ends up in [TopHealing.cs](Simulant/Content/U6b/Mechanics/TopHealing.cs). Read on 2026-12-29.

## Mitigation plan

[LPDU TOP Mitigation Sheet](https://docs.google.com/spreadsheets/d/1Dlnye-i7SZ0ZZ7TY7r8SKMu3nMj_PZI45zy2QqDzuCU), credited to LPDU Staff. LPDU's Discord may have a newer copy.

- The sheet says who presses what for which attack. Times come from the [cactbot timeline](https://raw.githubusercontent.com/OverlayPlugin/cactbot/main/ui/raidboss/data/06-ew/ultimate/the_omega_protocol.txt).
- For Pantokrator and Limitless Synergy it only says "Everything" for healers. Those presses are this project's own choice.
- A few presses are moved by some seconds so that every cooldown is ready again for the next one.

## Damage

| Source | Used for |
|---|---|
| [Tuufless](https://ffxiv.tuufless.com/elemental/top/mitigation/) | damage before mitigation, split by role |
| [Raw damage sheet](https://docs.google.com/spreadsheets/d/1PmSX_yO5GSykt3_Lkh3-LPAOeI2UosCIMLVxmwWEedE), built from logs and videos | autos and hits the first one leaves out |
| [Thaliak](https://thaliak.com/ultimates/top/) | cross-check |

- Amounts are per player, after sharing.
- P1 and the max HP were checked against recorded pulls. Tanks take 61% of what a melee takes from a raidwide, also measured there.
- P5 auto-attacks of Omega-F are a guess. No source has them.
- P6 Cosmo Memory and Magic Number are the values with the tank limit break up.

## Healing

Heals are worth 32 HP per potency, an estimate for best in slot gear at item level 635, without critical hits. Shields use the same number.
