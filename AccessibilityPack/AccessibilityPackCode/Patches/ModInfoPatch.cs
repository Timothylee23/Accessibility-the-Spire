using AccessibilityPack.AccessibilityPackCode.UI;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes.Screens.ModdingScreen;

namespace AccessibilityPack.AccessibilityPackCode.Patches;

// In the game's mod list (Settings > Mods), clicking a mod fills NModInfoContainer
// with its name, picture and description. When the selected mod is ours, we show an
// extra button there that opens our settings panel.
[HarmonyPatch(typeof(NModInfoContainer), nameof(NModInfoContainer.Fill))]
public static class ModInfoPatch {
    private const string ButtonName = "AccessibilityPackSettingsButton";

    public static void Postfix(NModInfoContainer __instance, Mod mod) {
        Button? button = __instance.GetNodeOrNull<Button>(ButtonName);
        if (button == null) {
            button = new Button();
            button.Name = ButtonName;
            button.Text = "Accessibility settings";
            button.AddThemeFontSizeOverride("font_size", 24);
            // Pin to the bottom-right corner of the info panel.
            button.AnchorLeft = 1.0f;
            button.AnchorRight = 1.0f;
            button.AnchorTop = 1.0f;
            button.AnchorBottom = 1.0f;
            button.OffsetLeft = -340;
            button.OffsetRight = -20;
            button.OffsetTop = -76;
            button.OffsetBottom = -20;
            button.Pressed += SettingsPanel.Open;
            __instance.AddChild(button);
        }
        button.Visible = mod.manifest?.id == MainFile.ModId;
    }
}
