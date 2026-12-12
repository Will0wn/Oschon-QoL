# Oschon QoL

Quality of life for Final Fantasy XIV, as a [Dalamud](https://github.com/goatcorp/Dalamud) plugin. Type `/oschon config` to open the settings.

## Features

### Crosshair mode

Tap a key (Alt by default) to enter and leave crosshair mode.

- The camera follows the mouse without holding any button.
- A gold crosshair sits in the middle of the screen and lights up when something you can target is under it.
- The crosshair can be resized, faded and moved up, down, left or right.
- Targeting, your choice of three:
  - **Off**: the crosshair only shows what is under it.
  - **Left click**: a left click targets what is under the crosshair.
  - **Aim**: the enemy under the crosshair becomes your target by itself. Aiming at nothing keeps the last one.
- The key works as a tap: Alt+1, Alt+Tab and AltGr never toggle the mode, and it also works while you walk.
- Esc leaves crosshair mode too.

### Spam F

Press F to talk to the nearest NPC, go on through dialogs, accept and hand in quests.

- Choices stay yours: F does nothing when the game asks you to pick an option, answer yes or no, or hand over items.
- F does nothing while you type in chat.
- The key can be changed.

Spam F presses the game's Confirm key for you. If you moved Confirm away from the numeric keypad 0 in the game's keybinds, set the same key in the Spam F settings.

### Objective Tracker

Leads you to where you are going.

- **Destination**: the flag on the map, the nearest objective of a tracked quest, or a place you pick yourself with **Go to**.
- **Minimap trail**: the walking path as a row of small dots on the minimap.
- **Dots on the ground**: the same path in front of you, plain or glowing (off by default).
- **Destination marker**: a golden pointer over the destination, or on the screen edge towards it, with the distance.
- **Other zones**: when the destination is in another zone, it leads to the zone line that gets closer, zone after zone. Where no walk exists it says so and tips the aetheryte to teleport to, among the ones you have unlocked.
- It stays off inside dungeons, trials, raids and PvP unless you untick that.

The path is worked out by the plugin itself, from the game's own scenery, with no other plugin needed. The first visit to a zone takes up to a minute to map (a percentage shows); after that the zone is saved and loads at once.

### Go to

Pick a zone, type the coordinates the map shows (for example 32.6 and 36.9) and press **Track**. **Stop tracking** goes back to flag and quests.

### Glamour advisor

Lists the gear in your inventory and Armoury Chest and says what to do with each piece:

- **Take it back**: it is in the Armoire, but one of your jobs still needs it.
- **Wear it**: better than what one of your jobs wears in that slot.
- **Keep**: part of a saved gear set.
- **Look first**: a job without a saved gear set could be wearing it.
- **Armoire**: no job of yours needs it, and the Armoire takes it for free.
- **Glamour Dresser**: no job of yours needs it; it goes in the Glamour Dresser, at one Glamour Prism.

It judges from your saved gear sets, so save one for every job you play. It sees what is in the Armoire only after you have opened the Armoire once, and it does not know what is in the Glamour Dresser. It only reads: it never moves anything.

### Menu button

One button on the rim of the minimap opens the plugin's menu: Settings, Go to and Glamour advisor. It can be moved around the rim, resized or hidden.

## Commands

| Command | What it does |
| --- | --- |
| `/oschon` | Enter or leave crosshair mode |
| `/oschon config` | Open the settings |
| `/oschon goto` | Open the Go to window |
| `/oschon glamour` | Open the glamour advisor |
| `/oschon size <pixels>` | Set the crosshair size |
| `/oschon input sendinput` or `message` | Choose how the camera lock reaches the game |

## Known limits

- Crosshair mode holds the right mouse button for you. With **Left click** targeting the game still gets your click, so the character walks forward while you hold it, as it does with both mouse buttons down.
- The crosshair does not see walls: a target behind one still lights it up.
- If the camera does not follow the mouse, try `/oschon input message`.
- Paths are for walking: doors, jumps, lifts, ferries and flying are not part of them. Some places that look connected may come out as not reachable.
- Zone lines are the only links between zones the tracker knows. Places you reach by talking to an NPC count as "no way on foot".
- Dots on the ground and the destination marker are drawn over the picture, so they show through walls.
- The saved zone maps take some disk space, about 16 MB for a large zone, in the plugin's configuration folder.

## Install

Oschon QoL is not in the official Dalamud plugin list. It needs [XIVLauncher](https://goatcorp.github.io/) with Dalamud on.

1. In game, open `/xlsettings` > Experimental > Custom Plugin Repositories.
2. Paste this link, press the plus button and save:

   ```
   https://raw.githubusercontent.com/Will0wn/Oschon-QoL/main/repo.json
   ```

3. Open `/xlplugins`, search for Oschon QoL and install it.

### From source

1. Install the .NET SDK 10.
2. Run `dotnet build -c Release` in the `OschonQoL` folder.
3. In game, open `/xlsettings` > Experimental > Dev Plugin Locations and add the full path of `OschonQoL\bin\Release\OschonQoL.dll`.
4. Open `/xlplugins` > Dev Tools and turn on Oschon QoL.

## Changes

See the [changelog](CHANGELOG.md).

## A word of caution

Third-party tools are not allowed by the game's terms of service. Oschon QoL never moves your character, does not automate play and sends nothing to anyone, but you use it at your own risk.

## License

Oschon QoL is free software under the [GNU General Public License version 3](LICENSE).

Under section 7(b) of the license, any work that uses or adapts this code must keep the [NOTICE](NOTICE) and credit Willown as the original author (or co-author) in its documentation, project description and credits.

Copyright (C) Willown

Path searches use [DotRecast](https://github.com/ikpil/DotRecast), under the zlib license.
