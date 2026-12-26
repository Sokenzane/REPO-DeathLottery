# Changelog

[1.0.8](#108---2026-12-26) · [1.0.7](#107---2026-12-26) · [1.0.6](#106---2026-12-26) · [1.0.5](#105---2026-12-26) · [1.0.4](#104---2026-12-25) · [1.0.3](#103---2026-12-25) · [1.0.2](#102---2026-12-24) · [1.0.1](#101---2026-12-23) · [1.0.0](#100---2026-12-22)

## [1.0.8] - 2026-12-26

### Changed

- Sounds are back to the loudness they had before 1.0.7, with the game's volume sliders at their default 75%. They still follow the sliders.

## [1.0.7] - 2026-12-26

### Changed

- The wheel's tune now follows the game's music volume, and every other sound its sound effects volume. The master volume applies to both. The mod's own volume setting still applies on top.

## [1.0.6] - 2026-12-26

### Changed

- The wheel no longer tells the whole map that someone died. Living players see and hear it only if they were within 15 metres of the death, or if they find the head before the spin. Everyone else just gets the consequences. Dead players still see every wheel.
- Last Will marks still show for the whole team.

### Added

- `WitnessesOnly` setting for the host, on by default. Turn it off to show every wheel to everyone, as before.

## [1.0.5] - 2026-12-26

### Changed

- The music starts quiet and muffled, then swells to full volume during the spin.
- The wheel takes longer to stop. Then the music cuts, the winning wedge lights up and the rest of the wheel goes dark.
- Exquisite Corpse goes from 2% to 5% and Funeral Tax from 18% to 15%. Settings files that still hold the old default chances switch to the new ones. Custom chances stay as they are.
- The skull reacts to the result: happy, angry or knocked out.
- The result card is green for a good prize, red for a bad one and grey when nothing happens. It slides in under the wheel instead of replacing it.
- When everyone is dead, the game waits up to 45 seconds for the last spins, up from 40.

## [1.0.4] - 2026-12-25

### Changed
- With [Sokenzane Mods Dev Menu](https://thunderstore.io/c/repo/p/Sokenzane/Sokenzane_Mods_Dev_Menu/) 1.8.0, the test commands are lines of its **F9** menu. Without it, the mod's own test menu works as before.

## [1.0.3] - 2026-12-25

### Changed

- New first line and introduction on the mod page. The mod itself is the same as 1.0.2.

## [1.0.2] - 2026-12-24

### Changed

- The wheel, its results and the ghost controls use the game's own font. Keys are yellow in the ghost controls and under the wheel.

## [1.0.1] - 2026-12-23

### Fixed

- In multiplayer, only the host's game knew about ghosts, the Exquisite Corpse, booby-trapped valuables and Last Will marks. Other players could not steer their head, see the monster or see the marks. Everyone in the game needs 1.0.1.

## [1.0.0] - 2026-12-22

### Added

- Spin a shared wheel after a death in solo or multiplayer. Eight prizes include a second chance at 25 HP, a minute as a ghost and a 2% chance to become the Exquisite Corpse.
- Each player gets one spin per level, with three at most for the team. Set both limits and the weight of each prize. Wedge widths show the odds. Choose your own volume, language and wheel size while alive.
- Earn Jackpot with Taxman Contracts 1.8.0. The optional test menu lets the host try each prize.
