using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace AccessibilityPack.AccessibilityPackCode.Config;

public enum PaletteType {
    Off,
    Deuteranopia,
    Protanopia,
    Tritanopia
}

// Every setting the mod has. Saved as JSON, so a property here = a line in the config file.
public class AccessibilityConfig {
    public const float MinScale = 0.8f;
    public const float MaxScale = 1.6f;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PaletteType Palette { get; set; } = PaletteType.Off;

    // Adds a text tag ("Attack", "Buff"...) under each enemy intent icon.
    public bool IntentLabels { get; set; } = false;

    public float CardTextScale { get; set; } = 1.0f;
    public float TooltipScale { get; set; } = 1.0f;
    public float CombatNumberScale { get; set; } = 1.0f;

    // Key that opens our settings panel from anywhere. A Godot Key enum name.
    public string SettingsHotkey { get; set; } = "F10";

    // Extra keys on top of the game's own bindings. Godot action name -> Godot Key name.
    public Dictionary<string, string> AltKeys { get; set; } = new Dictionary<string, string>();

    // Keeps hand-edited or old config files from putting the mod in a bad state.
    public void Sanitize() {
        CardTextScale = Math.Clamp(CardTextScale, MinScale, MaxScale);
        TooltipScale = Math.Clamp(TooltipScale, MinScale, MaxScale);
        CombatNumberScale = Math.Clamp(CombatNumberScale, MinScale, MaxScale);
        if (!Enum.TryParse<Key>(SettingsHotkey, out Key _)) {
            SettingsHotkey = "F10";
        }
        if (AltKeys == null) {
            AltKeys = new Dictionary<string, string>();
        }
    }
}

// Loads and saves the config file.
// Location: %APPDATA%\SlayTheSpire2\mod_configs\AccessibilityPack.json on Windows
// (Godot's "user data" folder for the game, the same place as the game's logs).
public static class ConfigStore {
    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { WriteIndented = true };

    public static AccessibilityConfig Current { get; private set; } = new AccessibilityConfig();

    public static string FilePath {
        get { return Path.Combine(OS.GetUserDataDir(), "mod_configs", "AccessibilityPack.json"); }
    }

    public static void Load() {
        try {
            if (File.Exists(FilePath)) {
                string json = File.ReadAllText(FilePath);
                AccessibilityConfig? loaded = JsonSerializer.Deserialize<AccessibilityConfig>(json, JsonOptions);
                if (loaded != null) {
                    Current = loaded;
                }
            }
        } catch (Exception e) {
            // A broken file should never stop the game from starting: fall back to defaults.
            MainFile.Logger.Warn($"Could not read config at {FilePath}, using defaults: {e.Message}");
            Current = new AccessibilityConfig();
        }
        Current.Sanitize();
    }

    public static void Save() {
        try {
            string? folder = Path.GetDirectoryName(FilePath);
            if (folder != null) {
                Directory.CreateDirectory(folder);
            }
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, JsonOptions));
        } catch (Exception e) {
            MainFile.Logger.Warn($"Could not save config to {FilePath}: {e.Message}");
        }
    }

    public static void ResetToDefaults() {
        Current = new AccessibilityConfig();
        Save();
    }
}
