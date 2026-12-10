using System.Reflection;
using AccessibilityPack.AccessibilityPackCode.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
// Godot also defines a Logger class, so say explicitly which one we mean.
using Logger = MegaCrit.Sts2.Core.Logging.Logger;

namespace AccessibilityPack.AccessibilityPackCode;

// Entry point. The game's ModManager scans our DLL for a class with [ModInitializer]
// and calls the named static method once at startup (see ModManager.CallModInitializer).
[ModInitializer(nameof(Initialize))]
public partial class MainFile : Node {
    public const string ModId = "AccessibilityPack";

    // The game's own logger; our lines show up in the game log tagged with ModId.
    public static Logger Logger { get; } = new Logger(ModId, LogType.Generic);

    public static void Initialize() {
        ConfigStore.Load();
        Logger.Info($"Config: {ConfigStore.FilePath}");

        // A Harmony instance is a named owner for our patches.
        Harmony harmony = new Harmony(ModId);
        ApplyPatches(harmony, Assembly.GetExecutingAssembly());
    }

    // harmony.PatchAll() would stop at the first patch that fails. Early-access updates
    // rename things often, so we apply each patch class on its own instead: if one game
    // method disappears, only that feature stops working, and the log says which one.
    private static void ApplyPatches(Harmony harmony, Assembly assembly) {
        int applied = 0;
        List<string> failed = new List<string>();

        foreach (Type type in AccessTools.GetTypesFromAssembly(assembly)) {
            if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) {
                continue;
            }
            try {
                harmony.CreateClassProcessor(type).Patch();
                applied++;
            } catch (Exception e) {
                failed.Add(type.Name);
                Logger.Error($"Patch {type.Name} failed (the game code probably changed): {e.GetBaseException().Message}");
            }
        }

        if (failed.Count == 0) {
            Logger.Info($"Accessibility Pack loaded: all {applied} patches applied.");
        } else {
            Logger.Warn($"Accessibility Pack loaded: {applied} patches applied, {failed.Count} failed: {string.Join(", ", failed)}");
        }
    }
}
