<div align="center">

<img src="src/GlassPad/img/glasspad_icon_256.png" width="120" alt="GlassPad"/>

# GlassPad

**An on-screen gamepad for Windows**

Turn the touchscreen on your handheld, UMPC, tablet, or laptop into a virtual Xbox controller.

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2011-informational)](https://www.microsoft.com/windows)
[![.NET](https://img.shields.io/badge/.NET-10-purple)](https://dotnet.microsoft.com/)
[![Ko-fi](https://img.shields.io/badge/Ko--fi-support%20me-ff5e5b?logo=ko-fi&logoColor=white)](https://ko-fi.com/dansunmi)

</div>

---

<div align="center">
  <table>
    <tr>
      <th align="center">Fixed sticks</th>
      <th align="center">Floating sticks</th>
    </tr>
    <tr>
      <td align="center" width="50%"><img src="src/GlassPad/img/screenshot 2026-06-09 231130.png" width="420" alt="GlassPad with fixed sticks"/></td>
      <td align="center" width="50%"><img src="src/GlassPad/img/glass_Floating.gif" width="420" alt="GlassPad floating sticks in action"/></td>
    </tr>
  </table>
</div>

---

## Features

- **Transparent overlay** — touches outside the controls and stick areas pass through to the game
- **Virtual Xbox controller** via HIDMaestro (UMDF2 Windows driver)
- Analog sticks, triggers, bumpers, face buttons, **L3 / R3**, D-pad (4-way / 8-way), guide button
- [**Floating sticks**](#stick-controls) — choose a touch area shape and dead zone for each stick independently
- **D-pad visual feedback** — cyan arm highlights on press; 8-way mode shows a surrounding ring
- **Edit mode** — drag and resize any button, adjust opacity, save layout
- Layout persists across sessions (`%AppData%\GlassPad\layout.json`)
- Driver installs or updates automatically when needed
- Minimal UI — FAB-style control hub, no window chrome

---

## Requirements

| | |
|---|---|
| OS | Windows 11 (22H2 or later recommended) |
| Architecture | x64 |
| .NET | [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) |
| Driver | HIDMaestro UMDF2 — installed automatically on first launch |
| Hardware | A PC with a touchscreen |

> **Administrator privileges are required on every launch** with HIDMaestro 2.x;
> Windows displays an elevation prompt when you open GlassPad.
> The SDK installs or updates its user-mode driver when needed.
>
> **Upgrading from GlassPad v1.0.1:** close the old app first. HIDMaestro 1.x and
> 2.x applications should not run together on the same PC; update other apps using
> HIDMaestro before running them together. The first 2.x launch updates the driver.
> See the upstream [migration notes](https://github.com/hifihedgehog/HIDMaestro/blob/v2.4.5/docs/MIGRATION.md).

---

## Build from Source

```bash
git clone https://github.com/dansunmi/GlassPad.git
cd GlassPad
dotnet build src/GlassPad/GlassPad.csproj -c Release
```

Requires **.NET 10 SDK**. The build references `lib/HIDMaestro/HIDMaestro.Core.dll` (included, MIT licensed).

To create the framework-dependent, single-file Windows build:

```powershell
dotnet publish src/GlassPad/GlassPad.csproj -c Release -p:PublishProfile=Windows
```

The output in `publish/win-x64/` includes `GlassPad.exe`, `GlassPad-LICENSE.txt`,
`HIDMaestro-LICENSE.txt`, and `THIRD-PARTY-NOTICES.txt`. Distribute these together.
The same notices are embedded in the executable and can be read offline from
**About → Open-source licenses**, even when only the EXE is copied.

Run the WPF stick, layout, SDK profile and axis-allocation checks without installing a driver:

```powershell
dotnet run --project src/GlassPad.PadTest -c Release -- --offline
```

For automated driver and XInput integration checks, open an **elevated terminal**:

```powershell
dotnet run --project src/GlassPad.PadTest -c Release -- --live
```

This installs/updates the driver and exercises the application's actual `PadService`:
buttons, eight D-pad directions, both sticks and triggers, combined input, reset,
100 press/release cycles, disposal and reconnection. It also checks the Xbox 360
fallback profile. Each input is read back through Windows `XInputGetState`.
Guide (outside that API's documented button bits) and physical touchscreen routing
are not covered. Test controllers are disposed when each phase ends.
Optional `--log <path>` saves the results; `--app <absolute-exe-path>` then launches
the published app, verifies its controller connection, and leaves it open.

Without a mode flag, PadTest runs the original manual Xbox 360 smoke test with
five A-button presses for inspection in `joy.cpl`.

---

## Usage

1. Launch `GlassPad.exe` and accept the **Administrator** prompt
2. The overlay appears full-screen and transparent — start your game
3. Tap **≡** at the top-center to open the control hub:

| Button | Action |
|--------|--------|
| **✕** | Quit GlassPad |
| **✎** | Edit layout — drag, resize, opacity slider, save |
| **ℹ** | About, controller status, and open-source licenses |
| **⊘** (hold) | Temporarily disable overlay |

### Stick controls

Open **≡ → ✎** and choose **Fixed** or **Floating** for each stick. New layouts
and layouts saved in v1.0.x start with both sticks set to **Fixed**.

- **Fixed** uses the center of the displayed stick. Touching off-center immediately
  moves the stick in that direction.
- **Floating** starts at neutral wherever you touch inside the dashed area. Drag
  from there to move, even past the edge. Lift your finger to return to neutral.
  The next touch sets a new center. Buttons and the D-pad take priority where they overlap the area.
- **Touch area** lets you choose **Rectangle** (default) or **Ellipse** for each
  floating stick. **Rectangle** accepts touches in all four corners of the area.
  The stick itself stays round and its sensitivity is the same with either shape.
- **Dead zone** ignores small movements around the floating center. Each stick
  starts at 5% and can be adjusted from 0% to 30%.

When you first select **Floating**, the touch area expands to 320 × 210
(smaller on compact screens), with a 10-pixel gap from the bottom and the
nearest side of the screen. If you moved the fixed stick, the area expands
around its center instead.

Drag the area to move it or drag its orange handle to resize it. A larger area
gives you more room to start a touch without requiring a longer drag for full input.
Tap **Save** to keep each stick's position and size separately for **Fixed** and
**Floating**. **Reset** restores both sticks to their default positions,
sizes, modes, touch area shapes and dead zones.

---

## Project Structure

```
src/
  GlassPad/          Main WPF overlay application
    Input/           DpadZone, StickZone, PadService (HIDMaestro wrapper)
    Overlay/         GamepadLayout, LayoutEditor, Win32Helper
    img/             App icon assets
lib/
  HIDMaestro/        HIDMaestro.Core.dll + LICENSE + third-party notices
```

---

## Known Limitations

- **Exclusive fullscreen is not supported.** Use **Windowed** or **Borderless Windowed** mode in your game settings. In exclusive fullscreen, the game takes over the entire display and the overlay cannot render on top of it.

- **Simultaneous button presses may not register correctly.** Due to a WPF touch-routing limitation, two buttons pressed at the exact same instant can sometimes be missed. This is a known issue currently under investigation. **Workaround:** press the second button ~0.1 seconds after the first — inputs staggered slightly this way work reliably.

- **Controller not recognized by the game?** Close GlassPad and relaunch it — this re-initializes the virtual controller and usually resolves the issue.

---

## Changelog

### v1.1.0
- Added **Floating** mode for each stick. Your first touch sets the center.
- Choose a rectangular or elliptical touch area and adjust the dead zone for each stick.
- GlassPad remembers separate positions and sizes for **Fixed** and **Floating** modes.
- Fixed off-center input after resizing fixed sticks, including non-square layouts.
- Updated HIDMaestro from **2.0.3 to 2.4.5**, including its license and third-party notices.

### v1.0.2
- Embed license texts and show them in **About → Open-source licenses**; include them in publish output
- Upgrade HIDMaestro from **1.3.15 to 2.0.3**, including its third-party notices
- Reuse the axes dictionary and cache profile axis keys instead of allocating per input
- Serialize input submission and disposal, and release controllers if the app closes during startup
- Show controller initialization status/errors and assembly versions in About

### v1.0.1
- Added **L3 / R3** buttons (left/right stick click) next to LB/RB

### v1.0.0
- Initial release

---

## Credits

- **[HIDMaestro SDK v2.4.5](https://github.com/hifihedgehog/HIDMaestro/releases/tag/v2.4.5)** — virtual controller driver ([MIT License](lib/HIDMaestro/LICENSE), [third-party notices](lib/HIDMaestro/THIRD-PARTY-NOTICES.txt))
- Built with C# / .NET 10 / WPF

---

## Support

If GlassPad is useful to you, consider buying me a coffee!

[![ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/dansunmi)

Blog: [blog.rpm.moe](https://blog.rpm.moe/)

---

## License

MIT — see [LICENSE](LICENSE)
