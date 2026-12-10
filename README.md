# Accessibility the Spire

**Accessibility Pack**: a Slay the Spire 2 mod (game v0.114.0) that adds colorblind palettes, bigger text, extra key bindings, and an in-game settings panel.

## Features

| Feature | What it does |
|---|---|
| Colorblind palettes | Off / Deuteranopia / Protanopia / Tritanopia. Recolors card costs, upgraded titles, `[green]`/`[red]` card text, buff/debuff popups, power numbers, 0-energy and 0-star counters, lethal-poison/doom HP text, targeting arrows, the End Turn warning, and shop prices. |
| Intent text | Optional text tag under enemy intent icons ("Attack", "Buff"...), using the game's own translated names. |
| Text size | Separate sliders (80–160%) for card text, tooltips, and combat numbers (HP, block, energy, power stacks, intent damage, floating damage/heal numbers). |
| Extra keys | A second key for end turn, select card 1–10, the piles, map, peek, and cancel. The game's own rebinding (Settings > Input) stays the main binding. |
| Settings | An **Accessibility** tab in the game's Settings screen, built from the game's own option picker, tick box, sliders and buttons, so it matches the other tabs and works with a controller. Also available as a pop-up: press **F10** anywhere, or use the **Accessibility settings** button in the game's mod list. Changes save immediately. |

Config file: `%APPDATA%\SlayTheSpire2\mod_configs\AccessibilityPack.json`

## Building

```
cd AccessibilityPack
dotnet build
```

The build copies the DLL and manifest into `<game>\mods\AccessibilityPack\`. The game must be restarted to pick up a new build.

To read the game's code, decompile it into the git-ignored `_decompiled/` folder:

```
$env:DOTNET_ROLL_FORWARD="Major"
ilspycmd -p -o _decompiled/sts2 "<game>\data_sts2_windows_x86_64\sts2.dll"
```

## Palette check

Colors were checked with a color-vision simulation (Machado 2009 model, full severity). Each number is the CIE76 ΔE between two colors seen by someone with the target vision type; higher means easier to tell apart, and under ~20 is hard.

| Pair (target vision) | Game colors | Mod palette |
|---|---|---|
| Good vs bad (deuteranopia) | 42 | 122 |
| Good vs bad (protanopia) | 79 | 117 |
| Enemy vs ally arrow (deuteranopia) | 45 | 122 |
| Enemy vs ally arrow (protanopia) | 38 | 117 |
| Cheaper vs costs more (tritanopia) | 18 | 54 |

## When the game updates

Early access changes code often. Each patch is applied on its own, so if a game method is renamed only that feature stops working, and the game log (`%APPDATA%\SlayTheSpire2\logs\godot.log`) shows `Patch <Name> failed`. To fix one:

1. Re-decompile sts2.dll.
2. Find the renamed method or field.
3. Update the name in the `[HarmonyPatch]` line or the `____field` parameter.

Most likely to break:
- private method names in quotes in `Patches/`
- private field names (`____energyLabel` and similar)
- the game color values copied into `ColorRemap`
- `MegaRichTextLabel._needsResize` and `AdjustFontSize`, used by card-text scaling
- `AbstractIntent.IntentTitle`
- the Settings tab: the private `_tabs` dictionary and `SwitchTabTo` method of `NSettingsTabManager`, and `NSettingsPanel.RefreshSize`
- the tab's game-style widgets (`UI/GameWidgets.cs`): the child-node names and protected fields of `NPaginator`, `NSettingsTickbox`, `NSettingsSlider` and `NSettingsButton`. If they can't be found, the tab logs `using plain controls` and falls back to standard Godot controls, so it keeps working, only with a plainer look.
