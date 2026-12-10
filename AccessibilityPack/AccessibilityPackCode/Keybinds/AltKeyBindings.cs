using AccessibilityPack.AccessibilityPackCode.Config;
using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace AccessibilityPack.AccessibilityPackCode.Keybinds;

// One action the player can give a second key.
public class BindableAction {
    public StringName Action;
    public string DisplayName;

    public BindableAction(StringName action, string displayName) {
        Action = action;
        DisplayName = displayName;
    }

    public string Id {
        get { return Action.ToString(); }
    }
}

// The game already lets you rebind these keys (Settings > Input). What it doesn't have
// is a SECOND key per action, which helps one-handed play or keeping your hand near
// the mouse. This class stores those extra keys.
public static class AltKeyBindings {
    // Same actions as the game's own NInputManager.remappableMKbInputs list.
    public static readonly List<BindableAction> Actions = new List<BindableAction> {
        new BindableAction(MegaInput.endTurn, "End turn"),
        new BindableAction(MegaInput.selectCard1, "Select card 1"),
        new BindableAction(MegaInput.selectCard2, "Select card 2"),
        new BindableAction(MegaInput.selectCard3, "Select card 3"),
        new BindableAction(MegaInput.selectCard4, "Select card 4"),
        new BindableAction(MegaInput.selectCard5, "Select card 5"),
        new BindableAction(MegaInput.selectCard6, "Select card 6"),
        new BindableAction(MegaInput.selectCard7, "Select card 7"),
        new BindableAction(MegaInput.selectCard8, "Select card 8"),
        new BindableAction(MegaInput.selectCard9, "Select card 9"),
        new BindableAction(MegaInput.selectCard10, "Select card 10"),
        new BindableAction(MegaInput.viewDrawPile, "View draw pile"),
        new BindableAction(MegaInput.viewDiscardPile, "View discard pile"),
        new BindableAction(MegaInput.viewDeckAndTabLeft, "View deck"),
        new BindableAction(MegaInput.viewExhaustPileAndTabRight, "View exhaust pile"),
        new BindableAction(MegaInput.viewMap, "View map"),
        new BindableAction(MegaInput.peek, "Peek"),
        new BindableAction(MegaInput.cancel, "Cancel / back")
    };

    public static Key GetAltKey(string actionId) {
        if (ConfigStore.Current.AltKeys.TryGetValue(actionId, out string? name) && Enum.TryParse<Key>(name, out Key key)) {
            return key;
        }
        return Key.None;
    }

    public static void SetAltKey(string actionId, Key key) {
        if (key == Key.None) {
            ConfigStore.Current.AltKeys.Remove(actionId);
        } else {
            ConfigStore.Current.AltKeys[actionId] = key.ToString();
        }
        ConfigStore.Save();
    }

    // The game's current main key for an action (whatever the player set in Settings > Input).
    public static Key GetPrimaryKey(StringName action) {
        NInputManager? input = NInputManager.Instance;
        if (input == null) {
            return Key.None;
        }
        return input.GetMKbHotkey(action);
    }

    public static string KeyName(Key key) {
        if (key == Key.None) {
            return "-";
        }
        return OS.GetKeycodeString(key);
    }

    // Returns a message explaining why the key can't be used, or null if it's fine.
    // Rule: one key = one action, so a key can't trigger two things at once.
    public static string? Validate(string actionId, Key key) {
        if (key == Key.Escape) {
            return "Escape is reserved (it cancels).";
        }
        if (key == Key.Backspace || key == Key.Delete) {
            return $"{KeyName(key)} is reserved (it clears the extra key).";
        }
        if (Enum.TryParse<Key>(ConfigStore.Current.SettingsHotkey, out Key settingsKey) && key == settingsKey) {
            return $"{KeyName(key)} opens this settings panel.";
        }
        foreach (StringName action in NInputManager.remappableMKbInputs) {
            if (GetPrimaryKey(action) == key) {
                return $"{KeyName(key)} is already the game's key for another action ({action}).";
            }
        }
        foreach (BindableAction other in Actions) {
            if (other.Id != actionId && GetAltKey(other.Id) == key) {
                return $"{KeyName(key)} is already the extra key for \"{other.DisplayName}\".";
            }
        }
        return null;
    }

    // Called for every key press the game handles. Sends the matching action the same
    // way the game's own NInputManager.ProcessHotkeyInput does.
    public static void HandleKey(InputEventKey keyEvent) {
        if (keyEvent.IsEcho() || ConfigStore.Current.AltKeys.Count == 0) {
            return;
        }
        foreach (BindableAction bindable in Actions) {
            if (GetAltKey(bindable.Id) != keyEvent.Keycode) {
                continue;
            }
            SendAction(bindable.Action, keyEvent.IsPressed());
            // The game always keeps "end turn" and "confirm" on the same key, and one
            // press fires both. Do the same for the extra key.
            if (bindable.Action == MegaInput.endTurn) {
                SendAction(MegaInput.confirm, keyEvent.IsPressed());
            }
        }
    }

    private static void SendAction(StringName action, bool pressed) {
        InputEventAction actionEvent = new InputEventAction();
        actionEvent.Action = action;
        actionEvent.Pressed = pressed;
        Input.ParseInputEvent(actionEvent);
    }
}
