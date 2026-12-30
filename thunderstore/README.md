# Marco's Bodyshop - A Tuning Garage For Schedule I

> 🛟 **Need help or found a bug?** Get support at [support.doodesch.de/marcosbodyshop](https://support.doodesch.de/marcosbodyshop).

📖 **Documentation:** [docs.doodesch.de/mods/marcosbodyshop/](https://docs.doodesch.de/mods/marcosbodyshop/)

> ⚠️ **A required mod is missing on Thunderstore?** Thunderstore sometimes takes one of my library mods off its listing, and then r2modman and Gale can't install it. Get it from Nexus Mods or GitHub instead and put the DLL into the `Mods` folder of your profile. Stuck? Ask in the [Discord](https://mods.doodesch.de).
>
> - **Chassis:** [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2918) · [GitHub](https://github.com/DooDesch-Mods/ScheduleOne-Chassis/releases/latest)
> - **Sideload:** [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2360) · [GitHub](https://github.com/DooDesch-Mods/ScheduleOne-Sideload/releases/latest)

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

![Ride heights](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/ride-height.jpg)
![A van as a Monster Truck](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/monster-truck.jpg)
![Paint](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/paint.jpg)
![The RV on Marco's lot](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-MarcosBodyshop/main/docs/img/rv.jpg)

## Requirements

- [MelonLoader](https://melonwiki.xyz/) 0.7.3 or newer
- [S1API](https://thunderstore.io/c/schedule-i/p/ifBars/S1API_Forked/) 3.2.1 or newer
- [Chassis](https://thunderstore.io/c/schedule-i/p/DooDesch/Chassis/) 1.16.0 or newer
- [Sideload](https://thunderstore.io/c/schedule-i/p/DooDesch/Sideload/) 1.37.0 or newer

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

If you have fun with it, a like on the [Thunderstore page](https://thunderstore.io/c/schedule-i/p/DooDesch/MarcosBodyshop/) really helps other people find it (thumbs up next to Download, you need to be logged in) - ty either way, and lemme know if anything breaks or you've got ideas
