<p align="center">
  <img src="https://raw.githubusercontent.com/Sokenzane/REPO-DeathLottery/main/icon.png" alt="" width="160">
</p>

# Death Lottery

**Adds a wheel to spin when you die. Come back to life, win cash for the team, or send them a monster.**

When someone dies, the wheel lights up for the dead and for anyone who was close enough to see it happen. The others only find out when the money moves or a monster changes direction. If it lands on the monster, one comes straight to the body.

**Everyone needs Death Lottery.** Works in solo and multiplayer. The host sets the rules. Each player controls their own language, volume and wheel size while alive.

## How to spin

Press **Jump** to spin. The wheel shows your current keyboard or controller binding. After ten seconds it spins by itself. If you leave, the team still gets the result.

Each player gets **one spin per level** and the team gets **three** at most by default.

<details>
<summary>Who sees the wheel, spin limits and solo runs</summary>

Each wheel plays one of two original tunes at random, a cursed fairground waltz or a game show theme. Everyone who sees the wheel hears the same one in sync.

Dead players always see the full wheel. Living players get a smaller one on the right and keep control of their character, but only if they witnessed the death:

- They were within **15 metres** when it happened. They keep the wheel even if they run away.
- Or they find the head before the wheel starts turning, within 15 metres and with no wall in between.

Everyone else sees and hears nothing, so the wheel doesn't give a death away. Last Will is the exception: its marks show for the whole team. The host can turn `WitnessesOnly` off to show every wheel to everyone.

When the scythe stops, the winning wedge lights up and the skull reacts. A second later the card appears and the prize takes effect. Green is good, red is bad and grey means nothing happened. If a prize has no valid target, the card explains why. There is no second draw.

Each player gets **one spin per level** and the team gets **three** at most by default. A player who comes back and dies again leaves the remaining spins to the others. Deaths queue in order. Deaths in the shop, lobby, arena and tutorial do not count.

Even the last player gets a turn if a spin is available. Resurrection can save a solo run. The game waits up to 45 seconds in total for outstanding spins when everyone is dead.

</details>

## Prizes

Eight prizes, from a 4% chance to come back with 25 HP to a monster called to the death spot.

<details>
<summary>The eight prizes and their chances</summary>

A wider wedge gives you a better chance. The default wheel has twelve wedges. The table adds up the chances for each prize.

| Prize | Chance | What happens |
|---|---:|---|
| Resurrection | 4% | Come back with 25 HP near the closest living teammate. If everyone died, return to the truck. |
| Life Insurance | 10% | Earn $3K plus $1K per level cleared, up to $12K. Pays once per level: the wedge then disappears for the whole team until the next level, and the other prizes share its space. |
| Last Will | 17% | Pilot your head and mark loot for 60 seconds. |
| Funeral Tax | 15% | Lose 5% of the loot already banked this level, rounded up to the next $1K. No extractions means no tax. The team can never lose more than it has. |
| Hungry Monster | 10% | The closest monster that can investigate gets called to the death spot for ten seconds. |
| Booby-Trapped Coffin | 17% | The closest loose valuable within 30 metres becomes three times as fragile for the level. It pulses red for five seconds, then glows faintly. Carts and extraction points protect their contents from selection. |
| Nothing | 22% | Better luck next life. |
| Exquisite Corpse | 5% | Your head grows wind-up teeth and chases your teammates for 30 seconds. |

</details>

<details>
<summary>Last Will: pilot your head and mark loot</summary>

Use your movement controls to steer your floating head. Aim at a valuable, an item or a prop within 25 metres and press **Grab** to mark it. It lights up for eight seconds, gets highlighted on every screen and goes on the map. A sound and a message confirm the mark. Walls and closed doors block your aim. Wait three seconds between marks. Use **Interact** to switch between your head and spectating. Revival ends Last Will early.

With my other mods installed, you can also mark vending machines from [Vending Machines](https://thunderstore.io/c/repo/p/Sokenzane/VendingMachines/), safes from [Safe Cracking](https://thunderstore.io/c/repo/p/Sokenzane/SafeCracking/) and the dealer from [Black Market](https://thunderstore.io/c/repo/p/Sokenzane/BlackMarket/). Their name and distance show on every screen.

</details>

<details>
<summary>Exquisite Corpse: the 5% wedge</summary>

Land on the thin gold wedge and take your new teeth for a spin. Use your movement controls to run, **Jump** to hop and **Grab** to bite the nearest teammate within 1.2 metres. A bite gives them a nudge and costs up to 2 HP. It can’t take them below 10 HP. Give the jaws three seconds to wind up again.

Stop steering for three seconds or switch views with **Interact** and your head takes over. It follows the closest teammate it can reach within 20 metres, or wanders and honks. Teammates can grab it, carry it to extraction or throw it. It wriggles but can’t bite while held. Revival ends the effect. If everyone is dead when the wheel stops, you just get the card.

</details>

## Installation

Use a mod manager (r2modman, Thunderstore Mod Manager): it also installs BepInEx. By hand, copy `DeathLottery.dll` into `BepInEx/plugins/`.

## Configuration

Edit `BepInEx/config/Sokenzane.DeathLottery.cfg` or use REPOConfig.

<details>
<summary>All settings, chances and wedges</summary>

| Section | Settings |
|---|---|
| General | Enabled (on), Language (Auto), SpinsPerLevel (3, range 1–10), SpinsPerPlayer (1, range 1–10), LastDeathWheel (on), WitnessesOnly (on), InsuranceCapK (12), TaxPercent (5), ExquisiteCorpseSeconds (30, range 10–120) |
| Wedges | ResurrectionChance, LifeInsuranceChance, LastWillChance, FuneralTaxChance, HungryMonsterChance, CoffinChance, NothingChance and ExquisiteCorpseChance (0–100 each) |
| Display and sound | LivingSize (40% of full size, range 25–60%), Volume (65%, set to 0 to mute) |
| Developer | DevMenuEnabled (off), DevMenuKey (PageDown) |

The host’s weights, spin limits, last-death and witness settings take effect next level. Each chance is the prize’s weight divided by the total. The weights can add up to any number. For example, weights of 30 and 10 give two prizes a 75% and 25% chance. A zero weight removes a prize.

Prizes over 12% get two equal wedges. The wheel splits a smaller prize too if needed to keep matching neighbours apart. If only one prize is enabled, it shares the wheel equally with Nothing. If only Nothing is enabled or every weight is zero, Nothing shares the wheel with Life Insurance.

</details>

<details>
<summary>Language: English and French</summary>

Set `Language` in **1. General** to `Auto`, `English` or `French`. Auto follows the game and uses English outside French. You can switch during play.

</details>

<details>
<summary>Test menu (off by default)</summary>

Enable the test menu and press **PageDown**, or use the optional [Sokenzane Mods Dev Menu](https://thunderstore.io/c/repo/p/Sokenzane/Sokenzane_Mods_Dev_Menu/) (**F9**). Use ↑ / ↓ to choose, ← / → to pick a test result and Enter to run it. The host can spin without dying, try effects, die for real, revive and reset the spin limits and Life Insurance. Test effects can change the run. Testing Resurrection, Last Will or Exquisite Corpse kills you first, then the wheel lands on it. In solo, the game waits until a Last Will or Exquisite Corpse test ends.

</details>

## With other mods

<details>
<summary>Jackpot contract and API</summary>

[Taxman Contracts](https://thunderstore.io/c/repo/p/Sokenzane/TaxmanContracts/) adds **Jackpot**. Land on Resurrection to earn a base reward of $25K. The contract is rare: 5% of the levels where it can be played, by default. Version 1.8.0 paid $10K and offered it more often. The Taxman never offers Jackpot alongside No Casualties. Test spins and direct effects do not count. A real death from the test menu does count.

`DeathLottery.DeathLotteryApi` exposes `IsEnabled()`, `SpinsLeft()` (-1 while the level starts), `JackpotCount()` and `JackpotPossible()` on the host.

</details>

## AI disclosure

This mod was made with generative AI. The code, texts and wheel art were made by OpenAI GPT-6.3 Astra. The design document, icon and review were done by Anthropic's Claude. Sokenzane designed and directed the mod.

## Source and license

[Source code](https://github.com/Sokenzane/REPO-DeathLottery) · [MIT license](LICENSE). Made by Sokenzane.
