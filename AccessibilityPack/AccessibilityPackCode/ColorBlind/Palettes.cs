using AccessibilityPack.AccessibilityPackCode.Config;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Helpers;

namespace AccessibilityPack.AccessibilityPackCode.ColorBlind;

// One colorblind palette: a replacement for each game color that carries meaning.
public class Palette {
    public Color Positive;          // game: StsColors.green (cheaper cost, buffs, upgraded text)
    public Color PositiveOutline;   // game: StsColors.energyGreenOutline
    public Color Negative;          // game: StsColors.red (can't afford, debuffs, 0 energy)
    public Color NegativeOutline;   // game: StsColors.unplayableEnergyCostOutline
    public Color Increased;         // game: StsColors.energyBlue (card cost went up)
    public Color IncreasedOutline;  // game: StsColors.energyBlueOutline
    public Color Poison;            // game: 76FF40, HP text when poison will kill
    public Color PoisonOutline;     // game: 074700
    public Color Doom;              // game: FB8DFF, HP text when doom will kill
    public Color DoomOutline;       // game: 2D1263
    public Color Enemy;             // game: StsColors.targetingArrowEnemy
    public Color Ally;              // game: StsColors.targetingArrowAlly

    public Palette(string positive, string positiveOutline, string negative, string negativeOutline,
            string increased, string increasedOutline, string poison, string poisonOutline,
            string doom, string doomOutline, string enemy, string ally) {
        Positive = new Color(positive);
        PositiveOutline = new Color(positiveOutline);
        Negative = new Color(negative);
        NegativeOutline = new Color(negativeOutline);
        Increased = new Color(increased);
        IncreasedOutline = new Color(increasedOutline);
        Poison = new Color(poison);
        PoisonOutline = new Color(poisonOutline);
        Doom = new Color(doom);
        DoomOutline = new Color(doomOutline);
        Enemy = new Color(enemy);
        Ally = new Color(ally);
    }
}

// The palettes. Colors were checked with a colorblindness simulation (Machado 2009 model):
// every pair the player must tell apart in the same spot stays clearly distinct for the
// target vision type (see README for the numbers).
public static class Palettes {
    // Red-green (most common). Good = sky blue, bad = orange.
    public static readonly Palette Deuteranopia = new Palette(
        "4DB8FF", "0D3A5C", "FF9F1C", "5C3300",
        "40FFFF", "20595C", "4DB8FF", "0D3A5C",
        "FFD23F", "5C4A00", "FF9F1C", "4DB8FF");

    // Red-green, but reds also look darker, so "bad" is a brighter amber.
    public static readonly Palette Protanopia = new Palette(
        "4DB8FF", "0D3A5C", "FFC233", "5C4500",
        "8A7CFF", "2A2266", "4DB8FF", "0D3A5C",
        "FFE680", "5C5200", "FFC233", "4DB8FF");

    // Blue-yellow. Red vs green is fine; green vs cyan (the game's "cost went up") is not.
    public static readonly Palette Tritanopia = new Palette(
        "3DFFB0", "0B4D33", "FF4D6A", "5C0F1E",
        "8A7CFF", "2A2266", "3DFFB0", "0B4D33",
        "FF8AD8", "5C1A4A", "FF4D6A", "3DFFB0");

    public static Palette? For(PaletteType type) {
        switch (type) {
            case PaletteType.Deuteranopia: return Deuteranopia;
            case PaletteType.Protanopia: return Protanopia;
            case PaletteType.Tritanopia: return Tritanopia;
            default: return null;
        }
    }
}

// Swaps a known game color for the active palette's color.
// Patches call this AFTER the game has set a color, so the game's own logic decides
// which meaning applies (cheaper / can't afford / ...) and we only change the shade.
public static class ColorRemap {
    // Game colors that StsColors doesn't name (copied from NHealthBar.RefreshText).
    private static readonly Color GamePoison = new Color("76FF40");
    private static readonly Color GamePoisonOutline = new Color("074700");
    private static readonly Color GameDoom = new Color("FB8DFF");
    private static readonly Color GameDoomOutline = new Color("2D1263");

    public static Palette? Active {
        get { return Palettes.For(ConfigStore.Current.Palette); }
    }

    public static Color Remap(Color c) {
        Palette? p = Active;
        if (p == null) {
            return c;
        }
        if (c == StsColors.green) return p.Positive;
        if (c == StsColors.energyGreenOutline) return p.PositiveOutline;
        if (c == StsColors.red) return p.Negative;
        if (c == StsColors.unplayableEnergyCostOutline) return p.NegativeOutline;
        if (c == StsColors.energyBlue) return p.Increased;
        if (c == StsColors.energyBlueOutline) return p.IncreasedOutline;
        if (c == GamePoison) return p.Poison;
        if (c == GamePoisonOutline) return p.PoisonOutline;
        if (c == GameDoom) return p.Doom;
        if (c == GameDoomOutline) return p.DoomOutline;
        if (c == StsColors.targetingArrowEnemy) return p.Enemy;
        if (c == StsColors.targetingArrowAlly) return p.Ally;
        return c;
    }

    // Labels get their color from "theme overrides" (AddThemeColorOverride in the game code).
    public static void RemapFontColors(Control? label) {
        if (label == null || !GodotObject.IsInstanceValid(label)) {
            return;
        }
        RemapThemeColor(label, ThemeConstants.Label.FontColor);
        RemapThemeColor(label, ThemeConstants.Label.FontOutlineColor);
    }

    // Other nodes are tinted through Modulate.
    public static void RemapModulate(CanvasItem? item) {
        if (item == null || !GodotObject.IsInstanceValid(item)) {
            return;
        }
        item.Modulate = Remap(item.Modulate);
    }

    private static void RemapThemeColor(Control control, StringName name) {
        if (!control.HasThemeColorOverride(name)) {
            return;
        }
        Color current = control.GetThemeColor(name);
        Color mapped = Remap(current);
        if (mapped != current) {
            control.AddThemeColorOverride(name, mapped);
        }
    }
}
