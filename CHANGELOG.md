# Changelog

All notable changes to Marco's Bodyshop are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/), and this
project adheres to Semantic Versioning.

## [1.5.1] - 2026-12-29

### Fixed
- Marco's menu now opens even when the game gives your player no id.

## [1.5.0] - 2026-12-24

### Added
- Marco installs every part live on your car: spray mist, sparks, wheels coming off. Space skips it.
- Ride Height: Low, Slammed, Off-Road, Donk on giant rims or a Monster Truck.
- Hydraulics in three stages: tap X to hop, hold X with W/A/S/D to lift a side. `HydraulicsKey` changes the key.
- Marco comments on what you buy and shows off the car when you leave.
- Every step has its own sound, from the impact wrench on the wheels to the starter that turns before the engine revs.

### Changed
- Needs Chassis 1.16.0 or newer.
- Live installs, ride heights and hydraulics have not been tested in co-op yet.

### Fixed
- Nitro pushes the car again on game version 0.4.8.

## [1.4.1] - 2026-12-24

### Fixed
- "Pimp my ride" is back in Marco's dialogue on game version 0.4.8 when the game runs in a language other than
  English.

## [1.4.0] - 2026-12-07

### Added
- Ready for game update 0.4.8 (also runs on 0.4.7).
- Texts follow the game language: German, French, Spanish, Italian, Portuguese, Japanese and Chinese.

### Changed
- Needs Chassis 1.15.1 and Sideload 1.37.0 or newer.

## [1.3.0] - 2026-11-16

### Added
- Roof Load switch in Marco's trunk menu: hides the load of Spare Tyres, Box Stack or Moving Day on one car, free and
  any time. The extra trunk slots stay.

## [1.2.1] - 2026-11-11

### Fixed
- A trunk size set by another mod now stays. Bodyshop no longer resizes every car every two seconds, which
  spammed the log and cost frame rate.

## [1.2.0] - 2026-11-09

### Added
- Marco sells three trunk upgrades (Spare Tyres, Box Stack, Moving Day) for up to 15 more trunk slots, each with its
  own load on the roof.
- Grip Tyres in the Tyres category: more grip, the opposite of the Drift Tyres. A car has one or the other.

### Changed
- The garage menu also checks S1API (3.2.1 or newer) and names every missing or outdated mod at once.
- The Thunderstore page links the required mods on Nexus Mods and GitHub, for when Thunderstore cannot install them.

### Fixed
- The paint and tuning camera no longer looks through the wall on long vans like the Veeper.

## [1.1.4] - 2026-11-03

### Fixed
- Marco names what is wrong with your Sideload install and the file to move (subfolder of Mods, copy in UserLibs or
  Plugins, too old) instead of always "1.35.0 or newer is missing".

## [1.1.3] - 2026-11-02

### Changed

- Thunderstore and Nexus Mods may now review the mod files: the license names their package review as an exception.

## [1.1.2] - 2026-10-29

### Fixed
- Marco's menu no longer opens with an empty list when Chassis is older than 1.8.0. Marco now says which version is needed.

## [1.1.1] - 2026-10-27

### Fixed
- Marco's menu no longer fades out and does nothing without Sideload 1.35.0 or newer. Marco now says that it is missing.
- A notice now points to `MelonLoader/Latest.log` when the menu fails to open or load.

## [1.1.0] - 2026-10-27

### Added
- Four new plain horns: Two-Tone, Air Horn, Short Beep and Euro Fanfare.
- Nitro shows in the stamina bar in blue.

### Changed
- Parts are paid from your bank balance, like Marco's respray.
- Performance parts cost 25 % more. Paint, lights and horns keep their prices.
- Nitro takes 90 seconds to refill.
- Needs Chassis 1.8.0.

### Fixed
- The stock horn plays in the menu.
- The nitro flames come out at the back of the RV, not under it.

## [1.0.1] - 2026-10-27

### Added
- German menu text. The menu follows the game language.

### Fixed
- The RV stands in front of the hall in full view of the camera while the menu is open.
- The cash label and the "more below" row are no longer cut off or unstyled.

## [1.0.0] - 2026-10-27

### Added
- Marco's "I'd like to repaint my vehicle" is now "Pimp my ride": two paints, lights, underglow, horns and
  performance parts in one garage menu. The lot in front of the hall takes the RV.
- Nitro: hold Left Ctrl for a boost with a nitrous rush and blue flames at the exhaust. `NitroKey`, `NitroBoost`,
  `NitroSeconds` and `NitroRechargeSeconds` set it.
- Six horns (clown, rubber duck, freight train, fanfare, La Cucaracha, bicycle), steering and weight stages, and
  underglow all around, on the sides only or front and back.
- Every pick shows on the car before you pay, and the camera fades out walls and people in the way. Enter, Space or D
  buys, A or Esc goes back, W/S or the arrow keys browse.
- Co-op: one player uses the menu at a time, the buyer pays, everyone sees the result.
- A radio on Marco's desk plays music while the menu is open, at your music volume. Picking another horn cuts the
  one still sounding.

### For mod authors
- `BodyshopApi` registers garages, bays, categories, entries, prices, unlock gates and camera shots.
- Cars with `ChassisApi.SetPaintTargets` get only custom paint; the stock colours would paint the hidden stock body.
