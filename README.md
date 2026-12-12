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

## Commands

| Command | What it does |
| --- | --- |
| `/oschon` | Enter or leave crosshair mode |
| `/oschon config` | Open the settings |
| `/oschon size <pixels>` | Set the crosshair size |
| `/oschon input sendinput` or `message` | Choose how the camera lock reaches the game |

## Known limits

- Crosshair mode holds the right mouse button for you. With **Left click** targeting the game still gets your click, so the character walks forward while you hold it, as it does with both mouse buttons down.
- The crosshair does not see walls: a target behind one still lights it up.
- If the camera does not follow the mouse, try `/oschon input message`.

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

Third-party tools are not allowed by the game's terms of service. Oschon QoL does not automate play and sends nothing to anyone, but you use it at your own risk.

## License

Oschon QoL is free software under the [GNU General Public License version 3](LICENSE).

Under section 7(b) of the license, any work that uses or adapts this code must keep the [NOTICE](NOTICE) and credit Willown as the original author (or co-author) in its documentation, project description and credits.

Copyright (C) Willown
