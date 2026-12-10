using AccessibilityPack.AccessibilityPackCode.Config;
using AccessibilityPack.AccessibilityPackCode.Keybinds;
using AccessibilityPack.AccessibilityPackCode.UI;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace AccessibilityPack.AccessibilityPackCode.Patches;

// NInputManager is the game's keyboard hub: Godot hands it every key press nobody else
// used (_UnhandledKeyInput), and it turns keys into game actions like "end turn".

// Extra keys. ProcessHotkeyInput is the game's mouse+keyboard-mode key handler; after it
// runs, we check our extra keys with the same safety checks it uses (not mid-transition,
// game window focused).
[HarmonyPatch(typeof(NInputManager), "ProcessHotkeyInput")]
public static class AltKeyPatch {
    public static void Postfix(InputEvent inputEvent) {
        if (inputEvent is not InputEventKey keyEvent) {
            return;
        }
        NGame? game = NGame.Instance;
        if (game == null || game.Transition.InTransition || !NGame.IsGameFocusedWindow()) {
            return;
        }
        AltKeyBindings.HandleKey(keyEvent);
    }
}

// Settings hotkey + keeping the game from reacting while our panel is open.
// This is a Prefix that can return false, which SKIPS the game's method for that one
// key press. We only skip when the panel is open (so pressing E in the panel doesn't
// end your turn) or when the key is our hotkey. A postfix can't do this: by the time
// it runs, the game has already acted on the key.
[HarmonyPatch(typeof(NInputManager), nameof(NInputManager._UnhandledKeyInput))]
public static class SettingsHotkeyPatch {
    public static bool Prefix(InputEvent inputEvent) {
        if (inputEvent is not InputEventKey keyEvent) {
            return true;
        }
        bool pressedNow = keyEvent.Pressed && !keyEvent.IsEcho();

        if (SettingsPanel.IsOpen) {
            if (pressedNow && keyEvent.Keycode == Key.Escape && !SettingsPanel.IsCapturingKey) {
                SettingsPanel.Close();
            }
            return false;
        }

        if (pressedNow && Enum.TryParse<Key>(ConfigStore.Current.SettingsHotkey, out Key hotkey) && keyEvent.Keycode == hotkey) {
            SettingsPanel.Open();
            return false;
        }
        return true;
    }
}

// Same idea for controller and other non-key input while the panel is open.
// Mouse clicks are already blocked by the panel's backdrop.
[HarmonyPatch(typeof(NInputManager), nameof(NInputManager._UnhandledInput))]
public static class BlockInputWhilePanelOpenPatch {
    public static bool Prefix() {
        return !SettingsPanel.IsOpen;
    }
}
