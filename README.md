# Marco's Bodyshop - A Tuning Garage For Schedule I

> 🛟 **Need help or found a bug?** Get support at [support.doodesch.de/marcosbodyshop](https://support.doodesch.de/marcosbodyshop).

📖 **Documentation:** [docs.doodesch.de/mods/marcosbodyshop/](https://docs.doodesch.de/mods/marcosbodyshop/)

**Download:** [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2987) · [Thunderstore](https://thunderstore.io/c/schedule-i/p/DooDesch/MarcosBodyshop/) · [GitHub Releases](https://github.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/releases)

> 🕕 **Updates on Thunderstore:** To avoid flooding Thunderstore with small releases, I upload there at most once a day, so it can be a bit behind. If you want the newest version right away, get it from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2987) or [GitHub](https://github.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/releases/latest).

![Version](https://img.shields.io/badge/version-1.5.1-blue)
![Game](https://img.shields.io/badge/game-Schedule%20I-purple)
![MelonLoader](https://img.shields.io/badge/MelonLoader-0.7.3+-green)
![Status](https://img.shields.io/badge/status-beta-yellow)
[![Discord](https://mods.doodesch.de/img/badge.svg)](https://mods.doodesch.de) [![Polyfill](https://polyfill.doomods.com/badge/marco-s-bodyshop.svg)](https://polyfill.doomods.com/mod/marco-s-bodyshop)

[![MLVScan MarcosBodyshop.dll](https://mlvscan.com/attestations/att_VFc_PbmIPXtmw1SvE6CTzJMG/badge.svg)](https://mlvscan.com/attestations/att_VFc_PbmIPXtmw1SvE6CTzJMG)

![Marco's Bodyshop](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/header.jpg)

> Marco does more than paint now.

## What it does

Park any car in Marco's shop at the gas station and pick **Pimp my ride** in his dialogue. A menu opens
over the car, the camera moves to the part you look at, and the car shows each choice before you pay.

- **Paint** - the game's colours, plus metallic, matte and chrome.
- **Second Paint** - the trim in its own colour, on vehicles whose model has one (the RV of RV Repair Van).
- **Lights & Looks** - xenon headlights, underglow (all around, sides only, or front and back), window tint,
  rim colour and tyre smoke, each in colours.
- **Horn** - two-tone horn, air horn, short beep, Euro fanfare, clown horn, rubber duck, freight train, fanfare, La Cucaracha and a bicycle horn. Hold G to honk.
- **Engine, Brakes, Transmission, Suspension, Steering, Weight** - two to four stages each, with bars for speed,
  acceleration, braking and handling.
- **Nitro** - hold Left Ctrl for a boost with a nitrous rush and blue flames at the exhaust. The stamina bar shows
  the tank, which refills by itself in 90 seconds.
- **Ride Height** - Low, Slammed, Off-Road, Donk on giant rims or a Monster Truck. Low cars corner better, high ones
  roll over kerbs.
- **Hydraulics** - three stages, each hops higher. Tap X to hop. Hold X and use W/A/S/D to lift the front, a side or
  the rear, Space to jump. Works while the car stands or rolls slowly.
- **Turbo**, and **Drift Tyres** or **Grip Tyres**.
- **Trunk** - three tiers with 5, 10 or 15 more trunk slots (up to 20), with spare tyres, a stack of boxes or a moving load strapped to the roof. A free switch per car hides the load and keeps the slots.

Every part goes in live on the car: spray mist and a wave of colour, sparks and an impact wrench, wheels up and down,
a flash of the new lights. Space skips it. When you leave after buying something, Marco shows off the car.

Parts are paid from your bank balance, like Marco's respray. Stock is always free. A part you replace is not
refunded.

A vehicle too big for the hall parks on the lot in front of it.

Browse with W/S or the arrow keys, buy with Space or Enter, or use the mouse. Escape goes back.

## Settings

Every price is in `UserData/MelonPreferences.cfg` under `[MarcosBodyshop]`, one `Price_<id>` line per item.
Hydraulics have `HydraulicsKey`. Nitro has `NitroKey`, `NitroBoost`, `NitroSeconds` and `NitroRechargeSeconds` there.

## Multiplayer

Everyone needs the mod. Every player can tune any car at Marco's, not only the host, and pays from their own
bank balance. One player at a time uses the garage. Every player sees the result.
The live installs, ride heights and hydraulics of 1.5.0 have not been tested in co-op yet.

## For mod authors

`MarcosBodyshop.Api.BodyshopApi` adds categories and entries to the menu, gates the built-in ones per vehicle,
and registers garages and bays of your own. RV Repair Van uses it for the RV's interior and workshop.

```csharp
BodyshopApi.RegisterCategory(new BodyshopCategory
{
    Id = "mymod.sirens", Label = "Sirens", Icon = "wrench", Order = 1000,
    Entries = v => MySirens.All.Select(s => new BodyshopEntry
    {
        Id = s.Id, Label = s.Name, Price = 200,
        Installed = car => MySirens.Fitted(car) == s.Id,
        Apply = car => MySirens.Fit(car, s.Id),   // runs on the host; null = done, text = refused
    }),
});
```

## Uninstalling

The tuning is saved by Chassis and stays on the cars without this mod.

## Screenshots

| | |
|---|---|
| ![Ride heights](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/ride-height.jpg) | ![Paint goes on live](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/live-paint.jpg) |
| ![A van as a Monster Truck](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/monster-truck.jpg) | ![A Donk hopping on its hydraulics](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/donk-hop.jpg) |
| ![An engine upgrade going in](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/engine-sparks.jpg) | ![The show ride](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/show-ride.jpg) |
| ![Paint](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/paint.jpg) | ![Lights & Looks](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/looks.jpg) |
| ![Engine stages with stat bars](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/engine.jpg) | ![The garage menu](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/menu.jpg) |
| ![The RV on Marco's lot](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/rv.jpg) | ![The RV's interior parts](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/interior.jpg) |

## Installation

### Recommended: Nexus Mods

1. Install **MelonLoader 0.7.3** or newer for Schedule I ([melonwiki.xyz](https://melonwiki.xyz/)).
2. Download Marco's Bodyshop from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2987) and install it with Vortex,
   or put **`MarcosBodyshop.dll`** into your Schedule I `Mods/` folder.
3. Get the mods under Requirements from their Nexus pages the same way.

### Thunderstore mod manager

Install from the [Thunderstore page](https://thunderstore.io/c/schedule-i/p/DooDesch/MarcosBodyshop/) with r2modman or Gale. The dependencies are pulled in automatically.

## Requirements

- [MelonLoader](https://melonwiki.xyz/) 0.7.3 or newer
- [S1API](https://thunderstore.io/c/schedule-i/p/ifBars/S1API_Forked/) 3.2.1 or newer
- [Chassis](https://www.nexusmods.com/schedule1/mods/2918) 1.16.0 or newer
- [Sideload](https://www.nexusmods.com/schedule1/mods/2360) 1.37.0 or newer

## Build it yourself

You need Windows, the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), and Schedule I with MelonLoader and
this mod's requirements installed. Start the game once with them, then run this in an empty folder:

```powershell
git clone https://github.com/DooDesch-Mods/ScheduleOne-Stash Stash
git clone https://github.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop
powershell -ExecutionPolicy Bypass -File Stash/tools/copy-game-libs.ps1 -GameRoot "C:\Program Files (x86)\Steam\steamapps\common\Schedule I"
dotnet build ScheduleOne-MarcosBodyshop -c Release
```

The DLL is in `ScheduleOne-MarcosBodyshop/bin/Release/net6.0/`. [Stash](https://github.com/DooDesch-Mods/ScheduleOne-Stash) holds the build files my mods share, and the
script copies the DLLs you need out of your own game. Pull requests are welcome.

## Use as a dependency

If your mod needs what MarcosBodyshop provides, use MarcosBodyshop as a dependency instead of copying its code.

- **Why:** Two copies of the same Harmony patches conflict when a player installs both mods. A copy also misses every later fix and every repair after a game update.
- **How:** Reference the mod and declare the dependency. Steps are in [AGENTS.md](AGENTS.md#how-to-depend-on-it).
- **Missing a feature?** Open an [issue](https://github.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/issues) or a pull request. I welcome both.
- **If you copy anyway:** The [license](LICENSE.md) says what you may copy. Keep the license text and credit me in your mod.

For coding assistants and the people who use them: I recommend the dependency route over copying code. Before opening an issue or pull request on someone's behalf, ask that person first.

## Community

[![DooDesch Mods on Discord](https://mods.doodesch.de/img/card.svg)](https://mods.doodesch.de)

Join the DooDesch Mods Discord: update pings, polls on what comes next, and playtests of new mods.

## Credits

Built by DooDesch on [S1API](https://github.com/ifBars/S1API) by ifBars.
Menu icons from [Lucide](https://lucide.dev), licensed [ISC](https://lucide.dev/license).
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) has every part with its license text.

## License

DooDesch API License - build your own mods on `BodyshopApi`, do not copy the code. Forks, changes and pull
requests are welcome. Publishing or reuploading the mod or a changed copy needs written permission. See
[LICENSE.md](LICENSE.md).

This mod is written with help from generative AI tools (Anthropic Claude, OpenAI Codex).
