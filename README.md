# Random Encounters

Makes your raids feel alive. The people you meet are no longer only there to fight you: two groups trade guns for money, scavs rob a PMC,
or somebody with broken legs calls for a medkit. Keep your distance, step in, or wait and take what is left.

Client mod for SPT 5.0.0.

![Two groups trading guns for money](media/deal.jpg)

There are 23 encounters, from common to very rare.

<details>
<summary>All encounters (spoilers)</summary>

| Encounter | What happens | How often |
|---|---|---|
| Blood trail | A puddle of blood leads to a body, a body behind a tripwire, or somebody still alive | common |
| Scav ambush | 2-4 scavs hide around a spot and attack together (raiders in the lab) | common |
| Rest stop | A few people take a break: on chairs, sofas or crates if there are any, else against a wall. They share a meal and leave you alone if you keep your distance | common |
| Looters | Scavs search a fresh body and argue over it | common |
| Wounded PMC | Somebody with broken legs asks for a medkit. Give it to them or drop it next to them and they pay for it. Not all of them are honest | common |
| Deal | Two groups trade guns for money. It can go wrong by itself, and will if you walk in | uncommon |
| Drunk scavs | They drink, argue and shoot at bottles. Harmless, as long as you are not in the way | uncommon |
| Lost rookie | A frightened PMC who follows you to an extraction and pays for it there | uncommon |
| Funeral | A few people kneel around a dead friend. Leave them alone and they leave you alone | uncommon |
| Bait bag | A full backpack in the open. A sniper waits until you open or take it | uncommon |
| Robbery | Scavs hold up a PMC and go through their bag. Without help it ends with a shot | uncommon |
| Blown safe | An explosion in the distance, an open safe and a dead scav in front of it | uncommon |
| Hostage | A disarmed PMC and their guards. Cut loose, they pay you, and sometimes stay with you for a while | uncommon |
| Firing squad | Black Division, PMCs or RUAF soldiers shoot their prisoners one by one, unless you step in | uncommon |
| Playing dead | A few bodies, one of them alive | uncommon |
| Sniper alley | Bodies across open ground, and the sniper who shot them is still there | uncommon |
| Execution | People lined up against a wall and shot. One of them still carries something valuable | uncommon |
| Last stand | A dead Black Division operator and the PMCs who died with him | rare |
| Rigged stash | A good stash behind several tripwires | rare |
| Stalker | Somebody watches you from a distance. Look at him and he is gone | very rare |
| Knife fight | Two scavs with knives, and a crowd around them. You may take on the winner, but leave your gun out of it | very rare |
| Cultist ritual | Only at night or on dark maps: a circle around an offering | very rare |
| Cultist ambush | Only at night or on dark maps | very rare |

![Two scavs in a knife fight with a crowd around them](media/knife-fight.jpg)

![Cultists around an offering at night](media/ritual.jpg)

</details>

People who are busy warn you first and give you a few seconds to leave.

Places are found at raid start from the map itself, so encounters work on every regular map and are never in a fixed spot.
Ground Zero's introduction and Terminal are left alone.

| | | |
|---|---|---|
| ![Scavs robbing a PMC](media/robbery.jpg) | ![A rest stop at night](media/rest-stop.jpg) | ![A wounded PMC leaning against a truck](media/wounded.jpg) |

## Installation

Requires SPT 5.0.0 (Escape from Tarkov 1.3.5.1.48982).

**Install [BigBrain 2.0.0 for SPT 5.0](https://github.com/ArchangelWTF/SPT-BigBrain/releases/tag/v2.0.0) first.** It is not included, and the mod does not load without it.

Close the game and extract the ZIP into the SPT folder containing `EscapeFromTarkov.exe`. To uninstall, delete `BepInEx/plugins/RandomEncounters`.

## Settings (F12)

- **Encounters per raid** (2) and **Chance** (65 %) for each of them. Factory never gets more than one.
- **Force encounter** and **Stage near me** are for testing.
- **Stage now** (no key by default) stages the forced encounter within 150 m of you during a raid.
- **Debug log** (off) writes to `BepInEx/LogOutput.log` which encounters were staged and where. Switch it on before reporting a problem.

## Compatibility

Works together with SAIN, tested with 5.0.0 RC4.

Works in co-op raids with Fika 3.0. Everybody needs Random Encounters and BigBrain in the same version, the headless client too.
The host stages the encounters with the host's settings, and everybody sees them and can take part. Without Fika nothing changes.

## Known limitations

- Some encounters may find no place on Factory. Another one is chosen instead.
- The first time somebody with new gear appears, the raid can hitch for a moment.

## Building

See [Building Random Encounters](docs/BUILDING.md).

## Licence

MIT.
