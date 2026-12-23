# Death Lottery development

[Build](#build) · [Runtime](#runtime) · [Game integration](#game-integration) · [Exquisite Corpse](#exquisite-corpse) · [Live checks](#live-checks)

## Build

Run from the project directory with .NET 8 and Windows PowerShell.

```powershell
dotnet restore tests/Tests.csproj --source "$env:USERPROFILE\.nuget\packages"
dotnet run --project tests -c Release --no-restore
.\scripts\build.ps1 -BuildOnly
.\scripts\package.ps1
```

The netstandard2.1 project references the game and BepInEx directly. Override `REPOManagedDir` and `BepInExCoreDir` on the dotnet command line for a different installation. The script selects the local NuGet cache when Krafs.Publicizer 2.3.0 is present. No REPOLib dependency.

The ZIP contains the manifest, README, changelog, license, icon and `BepInEx/plugins/DeathLottery/DeathLottery.dll`. The DLL embeds eight PNGs and two compressed streams for the head accessories. See [the art guide](ART.md#rebuild). Running the build script **without** `-BuildOnly` installs into Taxman Dev and creates `mods.yml.bak-lottery` on first install.

## Runtime

- [ART.md](ART.md) defines the sprite coordinates. Disc.cs draws a shaded annulus with gold dividers. WheelView.cs rotates it with the rim and alternating lamps, counter-rotates the badges and pivots the scythe at the hinge. The gold wedge shimmers at 18 Hz. Ticks use the twelve rim pegs at 15° + 30° × index.
- The overlay uses a 1080-unit reference height, a 750-unit full wheel and a default 300-unit living wheel. Opening the map lowers the small wheel and limits its width. TMP prefers the game's LiberationSans SDF, checks French characters and auto-sizes labels. There is no raycaster. Tunes.cs composes two loops off the main thread at startup: a D minor fairground waltz at 176 bpm and an A minor game show theme at 128 bpm. The host picks one per wheel with equal odds and syncs it. Each peer seeks to the position given by the shared clock and corrects a drift above 90 ms. Music.cs synthesizes the ticks and stings.
- Rules.cs contains the layout, easing, queue, timeout and economy calculations. The host reserves a spin at admission against the team limit and the player's own limit, keyed by Steam id in multiplayer, including deaths in the truck during a level. The wipe hold lasts through the final result card unless interrupted by revival, teardown or the original 40-second deadline. It draws a uniform angle to select a wedge by area, then draws a fresh random stop inside the central 84% of that wedge. The last 220 ms show the final angle. Section 2 uses relative integer weights with the Chance suffix. The seven retired count entries are bound and removed before the next save. A lone prize pairs evenly with Nothing, or Life Insurance for a Nothing-only or empty wheel. Results strictly above 12% split in two. A 2-to-1 wedge count requires splitting the thinner prize as well. Test spins use the default wheel if the forced outcome was disabled.
- Net.cs uses Photon event 168, protocol `DeathLottery/3`, plain arrays built by `Wire` in Snapshot.cs (never JsonUtility: it drops lists of plugin types without an error), a fresh round token, increasing revisions and a per-wheel serial. Snapshots carry effective weights, index and stop. Each peer rebuilds the same cumulative edges and rejects an inconsistent landing. Use the same build on all peers. The first snapshot echoes a client challenge. State changes and one-second heartbeats repair missed transitions. Only the current master supplies snapshots. Only the spinner can request a roll. The clock handles the Photon timestamp wrap. Head movement packets expire after 300 ms.
- The read-only API reports reserved spins as spent. Jackpot increments on a real Resurrection landing even if another mod has already revived the player. A zero remaining count can coexist with an unresolved final wheel. Taxman Contracts pays through its ordinary completion path.

## Game integration

- PlayerDeathDone supplies a single transition to disabled. The RunManager.Update patch combines the game's hold flag with the host's bounded queue check at its sole read. Vanilla retains both writes in ChangeLevel and GameDirectorStart. The two input patches filter Jump inside SpectateCamera.StateNormal and PlayerDeathHead.Update for the waiting local spinner.
- ReviveRPC reads the death head centre and subtracts 0.25 m. A reliable position event precedes the RPC. The patch substitutes the selected centre once without moving the head. The host checks a reachable navmesh point, floor and capsule clearance near the closest living player, or uses a clear truck spawn. Vanilla grants one HP and HealOther adds 24.
- ExtractionPoint.StateTaxReturn and StateComplete add the credited thousands to both run currency and total haul. RoundDirector.totalHaul tracks consumed objects in dollars. Tax uses the change in the credited total since this level began. StatSetRunCurrency writes an absolute host balance through PunManager, whose RPC also triggers a client HUD refresh. No separate reward replay occurs.
- Last Will enters the native Head state and saves the owner's energy settings. The host applies movement forces and validates pings from the physical head. Pings.cs traces from the head and treats Default, hinge and static grab colliders as blockers. Fixed props from the sibling mods are found on the host by component type name (VendingMachines.Cabinet, SafeCracking.SafeTag, BlackMarket.VendorVisual) and sent as a kind and a position: keep those names. Each peer marks the item discovered locally from the snapshot, replays the discover graphic every two seconds and lights the item for eight. The pinger's own peer traces first to report a hit, a miss or the cooldown. The driver's head renderers, legs included, cast shadows only while the head camera is active. Face() keeps the head aligned with the view because vanilla steering runs on a multiplayer master only and loses grip above 2 m/s. Life Insurance pays once per level: Wheel.Without removes the wedge and keeps the other proportions.
- Traps multiply the individual detector's fragilityMultiplier read in FixedUpdate. Temporary overrides still work. No shared asset or destruction path changes. Hungry Monster calls one EnemyStateInvestigate.Set repeatedly and never switches targets.

## Exquisite Corpse

- A corpse flag on the existing timed head mark selects the effect. The latest mark replaces the previous one. Ghost.cs shares the camera, input, force controller and light with Last Will. Only the host moves the body. Move packets expire after 300 ms. Hop and bite requests carry the mark start time and require the sender’s own spectated, unheld head. Jump charge and native head steering yield during this effect.
- After three seconds without movement, a hop or a bite, or immediately outside head view, the host follows a complete navmesh path of at most 20 m. It checks living players in distance order and otherwise tries short floor-supported steps. Carrying and the first 0.6 seconds of a throw suspend steering. Autopilot also pauses in an extraction point or active truck revival zone. The driver can take over again by moving.
- The host picks one nearby living victim through a wall and hinge visibility check. A manual miss also spends the three-second cooldown. The master’s reliable chomp event plays the sound and tells only the victim’s owner to clamp the damage against current HP and apply a small horizontal impulse. No tumble or release call is involved.
- Corpse.cs adds no colliders. The original grab layer and room triggers stay intact. Temporary rigidbody exclusions prevent contact with players, enemies, loose items, carts and hinges. The impact detector ignores these contacts and the head’s investigation sounds. Two enemy searches omit the head. An existing head grab is released through the enemy’s normal logic. Voice chat still plays but its head noise cannot call monsters.
- The leg visibility patch changes just the flag before the vanilla leg override timer. Accessory nodes follow the shaking head. A separate world audio source supplies synthesised honks, chomps and a final squeak with linear attenuation to 12 m. Expiry leaves the last confetti burst and squeak for 0.8 seconds. Early removal skips that finale. Reset, revival, disconnect and scene cleanup remove the rig and restore the contact mask. A normal wipe only shows the card. The developer test can hold a solo run for the full effect.

## Live checks

1. Try a solo wipe and two simultaneous deaths. Test Resurrection, Nothing, the 40-second cutoff, disconnect, an external revive and a scene change during a spin. Confirm normal game over after release.
2. Compare English and French with long names at 1280 × 720, 1920 × 1080 and 2560 × 1080. Try a rebound Jump, a gamepad and the map. Watch for HUD conflicts, peg timing and audio mix.
3. Join while a wheel is spinning and while a trap or ghost is active. Verify identical landings, owner-only input, a single cash change on both HUDs, tax before and after each extraction and money carried into the shop.
4. Test head movement, obstacles, Grab range, ping cooldown, map discovery and camera restoration. Break a trapped item and check an identical unmarked item. Test a monster already in chase and a room with none.
5. Check Jackpot with the mod absent, disabled, out of spins and without Resurrection. Redraw all contracts. Test a real final spin, one reward, forced test spins and the mutually exclusive pair.
6. Compare the selected index and final angle on two clients and a late joiner. Try weights 100 and 1, all zero, one result, disabled Resurrection and a disabled prize forced through the menu. Check old counts disappear and the new weights survive a restart.
7. Test a solo forced corpse, then two clients. Check the first-person view, leg visibility, idle chase, hopping, grab and throw, doors, valuable impacts, a nearby head grabber and voice chat. Check bites at 9, 10, 11 and 12 HP, a held item, a manual miss and an obstructed target. Listen near and beyond 12 m and with Volume at zero.
8. Test replacement in both directions, a normal wipe, a carried head at extraction, external revival, leaving, a level transition and natural timeout. Check ordinary collisions, charged jump, spectating energy, lights, sounds and accessories after each case.
