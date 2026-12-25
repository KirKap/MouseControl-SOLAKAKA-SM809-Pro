[![Русский](https://img.shields.io/badge/RU-%D0%A0%D1%83%D1%81%D1%81%D0%BA%D0%B8%D0%B9-2da44e?style=for-the-badge)](README.md) [![English](https://img.shields.io/badge/ENG-English-6e7781?style=for-the-badge)](README.en.md)

# SOLAKAKA SM809 Pro · Mouse Control 1.5.1

[![Release](https://img.shields.io/github/v/release/KirKap/MouseControl-SOLAKAKA-SM809-Pro?label=release)](https://github.com/KirKap/MouseControl-SOLAKAKA-SM809-Pro/releases/latest)
[![License: KirKap No-Anthropic 1.0](https://img.shields.io/badge/license-KirKap%20No--Anthropic%201.0-red.svg)](LICENSE)
![Windows x64](https://img.shields.io/badge/platform-Windows%20x64-0078D6.svg)
![.NET Framework 4.8](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4.svg)
[![Build](https://github.com/KirKap/MouseControl-SOLAKAKA-SM809-Pro/actions/workflows/build.yml/badge.svg)](https://github.com/KirKap/MouseControl-SOLAKAKA-SM809-Pro/actions/workflows/build.yml)

Independent portable utility for Windows x64 built with .NET Framework 4.8 and WPF. All assets are embedded in a single EXE. It uses the built-in Windows HID interface and needs no installation, service, account or browser.

> **This project is not affiliated with, endorsed by or sponsored by SOLAKAKA.** SOLAKAKA and SM809 Pro are trademarks of their respective owners. The names are used only to identify the compatible device. Mouse images are used to visualise the device in the interface.

## Download

Portable archive: [MouseControl-portable.zip](https://github.com/KirKap/MouseControl-SOLAKAKA-SM809-Pro/releases/latest/download/MouseControl-portable.zip) in [Releases](https://github.com/KirKap/MouseControl-SOLAKAKA-SM809-Pro/releases/latest). Extract it to a writable folder and run `MouseControl.exe`. No installation, account or administrator rights are required. Source snapshots are included in the automatic release archives.

## Videos

https://github.com/user-attachments/assets/7ece1aa9-e068-4c92-94b8-8e5eaf033c4f

*Interface overview · 1920 × 1142 · 60 fps*

https://github.com/user-attachments/assets/3b30b394-4dd7-42aa-bb0c-365a6334268a

*Rotation with both right grips*

## Screenshots

<img src="docs/media/main-dark.png" width="100%" alt="Buttons, dark theme">

<img src="docs/media/main-light.png" width="100%" alt="Buttons, light theme">

<img src="docs/media/panel-select.png" width="100%" alt="Side panel selection">

<img src="docs/media/fire-burst.png" width="100%" alt="Left-click burst (Fire)">

<img src="docs/media/macros.png" width="100%" alt="Macro library">

<img src="docs/media/settings.png" width="100%" alt="Settings">

<img src="docs/media/lighting-en.png" width="100%" alt="Lighting, English interface">

<img src="docs/media/device-en.png" width="100%" alt="Device, English interface">

## Package and driver

Windows HID is sufficient for MouseControl. Configuration works without vendor software. Optional vendor utilities for the SM809 Pro are available in the [official SOLAKAKA catalog](https://solakaka.com/pages/driver-download); they are not included in the package or this repository. The catalog lists a setup installer for SM809 Pro Classic and a web configurator for New Version. Check the revision under Device first, and do not run two configuration utilities at the same time.

## Getting started

1. Keep MouseControl.exe in a writable folder. To switch from Russian, open the last tab «Настройки», then choose English next to «Язык» at the top right. Switch back with Settings → Appearance → Language. The choice is saved immediately.
2. You can edit profiles without a connected mouse. The first profile uses New Version, a mint accent and red lighting. The profile revision is independent of the detected hardware.
3. Use a USB data cable, the 2.4G receiver or a Bluetooth pairing in Windows. Wake the mouse and close other configuration utilities. A charging cable alone does not indicate a USB data connection.
4. The indicator at the top shows connection status and battery level. Open the Device tab to see all three connection types. A highlighted connection means the mouse has reported its status. A receiver can be detected without an active mouse. If more than one connection responds, leave one active before writing. Bluetooth configuration depends on access to compatible HID reports. Try USB if you only see the device in Windows. Some older firmware may lack the required interface.
5. Version 1.5.1 applies changes automatically. For a first test select Off on the Lighting tab and wait for the status below. The charging indicator may keep blinking.

## Battery indicator

The compact battery stays at the top right beside the connection status. A dark outline keeps it visible in the light theme. It uses the accent color on 2.4G and Bluetooth. USB power or a charging report turns it yellow and adds a lightning bolt. The number shows the reported percentage, including during charging when available. A full report indicates 100. A dash means the level is unknown. An outlined gray battery with a cross means no single active mouse is confirmed. USB power can be present even with a full battery. See Device for details.

## Your data

All settings, profiles and shared macros are saved in Config\Vector.json next to the EXE. The preceding save is kept in Vector.json.bak. A damaged settings file is set aside with a timestamp. Include the Config folder when moving the app. File permission errors show the affected path. Changing the language keeps your profile names, macro names and button assignments intact. System file pickers use the Windows display language.

Opening the application, connecting or swapping panels does not write to the device. Edits and profile switches immediately apply the sections that differ. Each changed section is sent in full. Offline changes remain local until that section is edited while connected. The device report includes connection state, DPI stage, polling rate, charge, lighting effect and sensor. It does not provide a complete backup of existing bindings, DPI settings or macros. Writing Buttons and macros replaces the button map. Macro storage is cleared before loading assigned macros. An interrupted write may leave partial changes. Factory reset on Device is separate from restoring defaults for a local profile.

## Buttons and panels

On the Buttons page, all three views show key travel, held buttons and wheel rotation. Feedback runs only while the window is active. Leaving the tab, recording a shortcut, minimizing or switching windows clears the animation without changing your selection or profile.

Before connecting the SM809 Pro, you can preview clicks and scrolling with a regular mouse. For extra buttons, select the layout and profile matching the device. The app matches Windows input to assignments and uses reported stage changes for DPI. Duplicate actions, macros or events that the mouse does not expose may prevent identification of the physical switch. Feedback does not write to the mouse.

Select a button on the mouse or in the list. Click the magnifying glass to find an action, key or macro. Enter selects the first match. Assign a key, shortcut, click, burst, DPI change, media function, system action or macro. Classic protects the primary button. On New Version, assign left click to another top button, then select button 12 and click Unlock. Buttons 12 and 16 share a macro slot. Only one can have a macro at a time. Scroll direction assignments require New Version and do not support macros.

Select the trigger button and open Left-click burst (Fire). The arrow shows the expected result. Set an interval of 5–255 ms and a count of 1–255 clicks. Infinite clicks repeats until you release the trigger. Choose Assign burst, then Write to mouse and select Buttons and macros. After writing, select Test clicks and hold the trigger over the test area. The counters show the clicks Windows delivers. For another mouse button or a keyboard key, create a While held macro.

In Buttons → Side → Switch panel, select the installed 9-button or 3-button panel. Clicking the selected panel reattaches it. Cancel or Esc restores the previous view. Panel choice is manual because the status report has no confirmed panel identifier. The compact panel uses buttons 1, 4 and 9 of the same mapping. The active panel takes priority when loading legacy profiles.

Open keyboard accepts physical keystrokes or clicks on the diagram. Click modifiers first for a combination or use Assign modifiers for a standalone modifier. More keys includes F13–F24.

The light openings inside the panel recess follow the LED color. Mechanical sockets stay dark. The panel animation follows the rotation speed setting.

Under Settings → Right side panel, select Finger rest or Slim grip. The choice takes effect instantly in the Top and Scroll views and in their rotation frames. The part visible inside the grille is illustrative. This cosmetic setting is shared across profiles and is never sent to the mouse.

Switch between Side and Top at any point to reverse the rotation from the current angle. For instant changes, turn off rotation in Settings.

## Shortcuts and macros

In Keyboard, leave Record delays off for a key with Ctrl, Shift, Alt or Win. Turn it on to capture the order and timing of key presses and releases as an assigned macro. Release the keys to finish or press Esc to cancel. Left and right modifiers can also be assigned individually.

Use the folder icon in Macros to organize, import or export folders or the whole library. Search by name or folder, drag steps to reorder them and use the clock icon to apply a common delay or restore original timing.

During recording, keys are captured while the app is active. Clicks and wheel events are recorded only on the highlighted pad. Press Esc to stop. Wheel events require New Version. Add cursor movements and pauses manually. Delays range from 0 to 4095 ms per event. The local format supports 125 steps, Hub supports 120. Select 1–255 repeats, repeat while held or repeat until the next press. Actual onboard capacity requires testing.

Editing a shared macro updates every linked local profile. Duplicate it for independent changes. Use regular JSON export for the shared layout. In Profiles, Export for web driver saves one active layout. New Version offers the earlier format and SOLAKAKA Hub. Hub excludes DPI stage colors, cursor moves and macros on button 16. The earlier format excludes wheel events in macros and a remapped primary button. Review bindings and timing before writing an imported profile.

## DPI, sensor and power

Hover over the circled i beside a setting for details. Configure up to six DPI stages from 200 to 24,000 in increments of 100. X and Y sensitivity are linked. Both official configurators enable six stages despite the eight presets mentioned on the product page. Available profile rates are 125, 250, 500 and 1000 Hz. Choose each stage's indicator color, polling rate, lift-off distance, angle snapping, Motion Sync, jitter smoothing and sleep behavior. The live polling rate beside the connection type comes from the mouse. The buttons below it and the footer show the profile rate. If the device reports a 250 Hz limit, the app blocks writes that would exceed that rate. Older profiles can still be opened to correct stages below 200 DPI. New Version checks the reported stage and polling rate after writing. Open Settings → Windows mouse settings for pointer and scroll options.

## Lighting

The preview uses the selected effect on the side buttons, the DPI stage color on the wheel and independent cycling colors on the logo. The indicator below the wheel pulses in sync and stays steady at 100% charge. Off turns off all three. This is based on owner observations. Only the mode number is available in the device report. Changing the movement lighting option also applies the sleep and wake settings.

## Settings and tray

Choose a theme, accent color and rotation speed for all profiles. Off switches views instantly. Disabling Windows animations also makes transitions instant. The sun or moon at the top switches themes. The colored circle opens the color picker.

Start with Windows is off by default. Enable it for the current Windows user and choose Open window or System tray. Disable startup before moving or deleting the EXE. Manual startup opens the window. Running the EXE again from the same folder restores the current instance.

Closing the window or hiding it in the tray saves its position, size and maximized state in Config\Vector.json next to the EXE. Closing a minimized window restores its previous visible state next time. If the monitor is disconnected or the resolution changes, the app adjusts its position to keep the window accessible.

Minimize to tray on close is independent of startup. When enabled, the X hides the window. The minimize button still uses the taskbar. Double-click the tray icon with the left mouse button to restore the window on the same tab. A single left-click does nothing. Right-click to open the menu and select Exit to quit.

Windows stores the startup command with --autostart under HKCU\Software\Microsoft\Windows\CurrentVersion\Run as SM809 Pro Control. Copying the settings file does not register startup. The --demo option shows the rotation sequence once. A click or key press stops the demonstration.

## Choosing a color

Click the colored circle at the top of the window to change the interface accent. The same picker opens when you select a DPI stage color or, on New Version, choose Lighting → Solid color.

Choose one of 24 colors by name on the right. A check mark and border indicate an exact match. On the left, pick any shade or enter a HEX code (such as #67EDAC) or R, G and B values from 0 to 255. The ≈ sign indicates the closest name in the list. Apply saves the exact color code.

Press Tab to move between controls. Use the arrow keys to navigate the list, adjust hue on the strip or change saturation and brightness in the color field. Hold Shift for larger adjustments. Restore brings back the original color. Esc closes the picker without saving.

## Firmware and networking

Device → Check for updates contacts the official catalog only on request. For Classic, the app compares the archive checksum in memory with the reference from build time. A changed package does not establish that your installed firmware is outdated. At the time of verification the catalog had no separate New Version firmware. The HID version is independent of firmware. The app never installs firmware or runs downloaded files. Visit manufacturer website opens the catalog in a browser.


## Development

Use PowerShell in the project directory with the Windows x64 .NET Framework compiler. The native code in `native` builds without npm or NuGet.

```powershell
.\build.ps1
.\build.ps1 -Test
.\build.ps1 -Render
.\build.ps1 -Package
```

The `.\build.ps1 -Package` command builds `MouseControl.exe` and the portable archive `MouseControl-portable.zip`.

Tests cover simulated HID traffic and acknowledgments, connection changes, persistence, import and export, both languages, alignment, tooltips, transitions and resizing. Preview captures use simulated reports and never send settings to hardware.

The VID is 04F3. The Bluetooth PIDs are 026D and 809D, USB uses 026E and 809E, and the 2.4G receiver uses 026F and 809F. Writes require a compatible interface and confirmation of the PAW3311 sensor. Status uses Input Report 4 and Feature Report 5. Configuration and acknowledgments use Feature Report 6. The byte checksum includes the report ID. Button bindings use two packets in device order. Macro chunks contain up to 25 bytes.

Run `.\build.ps1 -TrayTest` in an interactive Windows session to check single and double left-clicks, right-clicks, the menu and tooltip in both languages, launch, hiding, exit, window placement, resizing and mouse diagram hit targets. The test leaves Windows startup registration unchanged.

After the render build, run `.\artifacts\Render.exe showcase` for the complete 1920 × 1142 WPF frame sequence at 60 fps in `artifacts/showcase-frames`. The preview uses simulated input and device data to show button travel, scrolling, rotations, both grips, panel swaps, Fire and macro recording. The `demo` and `panels` modes render just rotations or left panel swaps into `artifacts/frames` and `artifacts/panel-frames`.

Run `.\artifacts\Render.exe turn` to capture Side → Top → Side with both right grips in `artifacts/turn-frames`. The demo switches grips in Settings halfway through.

### Compatibility review

Read the [feature review](DRIVER-AUDIT.md#english) for revision differences, Windows Classic findings and testing limits. Run `python tests/VendorAudit.py` for the local check or add `--live` to check public files. The app works offline without Python.

## References

- [Product page](https://solakaka.com/products/solakaka-sm809-pro-gaming-mouse) and [official download catalog](https://solakaka.com/pages/driver-download)
- The [Classic](https://driver.yuandaxin-tech.com/HYX/V1000_SM809_3311/) and [New Version](https://driver.yuandaxin-tech.com/HYX/V1000_SM809_3311_Full/) configurators were consulted for compatibility. No executable code from either is embedded in MouseControl.
- [Panel diagram](https://cdn.shopify.com/s/files/1/0910/3661/4959/files/SOLAKAKASM809ProMMOGamingMouse-black_7.png?v=1778122360), [side view](https://solakaka.com/cdn/shop/files/SM809_Pro.png?v=1736147265) and [top view](https://cdn.shopify.com/s/files/1/0910/3661/4959/files/SOLAKAKASM809ProMMOGamingMouse-black_2.png?v=1778122360). Product names and photos belong to their respective owners.

## License

This project is distributed under the [KirKap No-Anthropic License 1.0](LICENSE) (`LicenseRef-KirKap-No-Anthropic-1.0`). It is a source-available license based on MITNC-1.0: it grants permission to use, modify and distribute the code to everyone except Anthropic, PBC, its affiliates, persons acting on their behalf and **any users of Anthropic products or services** (including Claude, Claude Code, Claude.ai and the Claude API), for any purpose. The license is not OSI-approved and is not open source under the Open Source Definition.
