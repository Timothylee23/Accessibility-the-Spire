using System.Text;
using Godot;

namespace AccessibilityPack.AccessibilityPackCode.UI;

// Developer tool: writes the structure of a part of the game's UI (node names, types,
// sizes, text) to a text file, so we can see how the game builds its screens without
// the editor. Only runs if the trigger file exists:
//   %APPDATA%\SlayTheSpire2\mod_configs\AccessibilityPack.dump-ui
// Output goes next to it: AccessibilityPack.ui-dump.txt
public static class UiDump {
    private static string Folder {
        get { return Path.Combine(OS.GetUserDataDir(), "mod_configs"); }
    }

    public static bool Enabled {
        get { return File.Exists(Path.Combine(Folder, "AccessibilityPack.dump-ui")); }
    }

    public static void Write(string title, Node root, int maxDepth) {
        if (!Enabled) {
            return;
        }
        try {
            StringBuilder text = new StringBuilder();
            text.AppendLine($"===== {title} =====");
            Append(text, root, 0, maxDepth);
            File.AppendAllText(Path.Combine(Folder, "AccessibilityPack.ui-dump.txt"), text.ToString());
        } catch (Exception e) {
            MainFile.Logger.Warn($"UI dump failed: {e.Message}");
        }
    }

    private static void Append(StringBuilder text, Node node, int depth, int maxDepth) {
        text.Append(new string(' ', depth * 2));
        text.Append($"{node.Name} [{node.GetType().Name}/{node.GetClass()}]");
        if (node.IsUniqueNameInOwner()) {
            text.Append(" %unique");
        }
        if (node is Control control) {
            text.Append($" pos={control.Position} size={control.Size} min={control.CustomMinimumSize} vis={control.Visible} focus={control.FocusMode}");
            if (control.Scale != Vector2.One) {
                text.Append($" scale={control.Scale}");
            }
        }
        if (node is Label label && label.Text.Length > 0) {
            text.Append($" text=\"{Shorten(label.Text)}\"");
        }
        if (node is RichTextLabel rich && rich.Text.Length > 0) {
            text.Append($" text=\"{Shorten(rich.Text)}\"");
        }
        text.AppendLine();
        if (depth >= maxDepth) {
            return;
        }
        foreach (Node child in node.GetChildren()) {
            Append(text, child, depth + 1, maxDepth);
        }
    }

    private static string Shorten(string s) {
        s = s.Replace("\n", "\\n");
        return s.Length > 60 ? s.Substring(0, 60) + "..." : s;
    }
}
