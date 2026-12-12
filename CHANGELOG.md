# Changelog

Newest first. Each version lists what was added, changed and fixed.

## 0.2.3 - 2026-12-12

### Fixed

- The glamour advisor only looked at the job in use, so it could send gear another job still wears to the Armoire. It now reads the saved gear sets of every job: a piece in a gear set is marked "Keep", and a piece a job without a gear set could be wearing is marked "Look first". Pieces already in the Armoire that a job still needs are listed as "Take it back" (open the Armoire once so they can be read).

## 0.2.2 - 2026-12-12

### Fixed

- "Glamour advisor" was missing from the minimap button's menu in 0.2.1 (the window only opened with `/oschon glamour`).

## 0.2.1 - 2026-12-12

### Added

- Glamour advisor, in the minimap button's menu (or `/oschon glamour`): it lists the gear in your inventory and Armoury Chest and says, piece by piece, whether to wear it, put it in the Armoire (free) or in the Glamour Dresser (one Glamour Prism).

### Changed

- The plugin description is shorter and split by feature.

## 0.2.0 - 2026-12-12

### Added

- Objective Tracker: leads you to the flag on the map or to the nearest objective of a tracked quest.
  - The walking path shows on the minimap as a row of small dots, and optionally as dots on the ground, plain or glowing (off by default).
  - A golden pointer in the style of the crosshair marks the destination, or sits on the screen edge towards it, with the distance.
  - A destination in another zone leads to the zone line that gets closer to it, zone after zone. Where no walk exists the plugin says so and tips the aetheryte to teleport to, among the ones you have unlocked.
  - The path is worked out by the plugin itself from the game's own scenery. The first visit to a zone takes up to a minute to map, with a percentage on screen, then the map is saved.
  - It stays off inside instanced duties (dungeons, trials, raids, PvP) and does not map them. A checkbox turns this off.
- Go to (`/oschon goto`): pick a zone, type the map coordinates, press Track.
- A button on the rim of the minimap that opens the plugin's menu: Settings and Go to. Position, size and visibility are in the new "Menu button" tab, with "Auto adjust" to put it back on the rim.
- "Reset to defaults" at the bottom of every settings tab, for that tab only.

### Changed

- New installs start with the crosshair 5% above the middle of the screen and with targeting on "Aim". Saved settings are not touched.

### Fixed

- The plugin icon was missing after installing from the repository link.

## 0.1.0 - 2026-12-12

First version.

### Added

- Crosshair mode: tap a key (Alt by default) to lock the camera to the mouse, with a gold crosshair that lights up over a target.
- Esc also leaves crosshair mode (can be turned off).
- Crosshair settings: size, opacity, height and horizontal offset, target tolerance.
- Targeting modes: Off, Left click, Aim.
- Spam F: press F to talk to the nearest NPC, go on through dialogs, accept and hand in quests. Choices stay yours.
- Settings window (`/oschon config`), with keys chosen by pressing them.
- Plugin icon.
