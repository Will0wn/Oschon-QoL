# Changelog

Newest first. Each version lists what was added, changed and fixed.

## Unreleased

### Changed

- New installs start with the crosshair 5% above the middle of the screen and with targeting on "Aim". Saved settings are not touched.

### Added

- "Reset to defaults" at the bottom of every settings tab, for that tab only.
- A button on the rim of the minimap that opens the plugin's menu; its first entry opens the settings. Position, size and visibility are in the new "Menu button" tab.
- Objective Tracker: a marker over your destination (on the screen edge when it is out of view). The destination is the flag on the map or the nearest objective of a tracked quest, inside the zone you are in.
- The walking path shows on the minimap, as a row of small markers, and optionally as dots on the ground (off by default).
- A destination in another zone leads to the zone line that gets closer to it, zone after zone. Zones joined only by teleport, ferry, airship or a talk with an NPC are not linked: the plugin says so, and tips the aetheryte to teleport to among the ones you have unlocked.
- The path is worked out by the plugin itself from the game's own scenery. The first visit to a zone takes up to a minute to map, then the map is saved.

## 0.1.1 - 2026-12-12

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
