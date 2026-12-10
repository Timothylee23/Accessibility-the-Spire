using AccessibilityPack.AccessibilityPackCode.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace AccessibilityPack.AccessibilityPackCode.Patches;

// Intent icons are pictures (NIntent draws texture frames), so we can't recolor them
// cleanly. Instead we add a text tag under each one, which helps everyone who has
// trouble telling icons apart, whatever the reason.
//
// NIntent.UpdateVisuals runs whenever an enemy's intent is set or the combat state
// changes, so the tag stays in sync. We add one Godot Label as a child of the game's
// "_intentHolder" node, named so we can find it again instead of making a new one.
[HarmonyPatch(typeof(NIntent), "UpdateVisuals")]
public static class IntentLabelPatch {
    private const string TagName = "AccessibilityPackIntentTag";

    public static void Postfix(Control ____intentHolder, AbstractIntent ____intent) {
        if (____intentHolder == null || !GodotObject.IsInstanceValid(____intentHolder)) {
            return;
        }
        Label? tag = ____intentHolder.GetNodeOrNull<Label>(TagName);

        if (!ConfigStore.Current.IntentLabels || ____intent == null) {
            if (tag != null) {
                tag.Visible = false;
            }
            return;
        }

        if (tag == null) {
            tag = CreateTag();
            ____intentHolder.AddChild(tag);
        }
        tag.Text = GetIntentName(____intent);
        tag.Visible = true;
    }

    private static Label CreateTag() {
        Label tag = new Label();
        tag.Name = TagName;
        tag.MouseFilter = Control.MouseFilterEnum.Ignore;
        tag.HorizontalAlignment = HorizontalAlignment.Center;
        // Anchor to the bottom-center of the intent holder, 160px wide, just below it.
        tag.AnchorLeft = 0.5f;
        tag.AnchorRight = 0.5f;
        tag.AnchorTop = 1.0f;
        tag.AnchorBottom = 1.0f;
        tag.OffsetLeft = -80;
        tag.OffsetRight = 80;
        tag.OffsetTop = 0;
        tag.OffsetBottom = 26;
        tag.AddThemeFontSizeOverride("font_size", 18);
        tag.AddThemeConstantOverride("outline_size", 6);
        tag.AddThemeColorOverride("font_outline_color", Colors.Black);
        return tag;
    }

    // Uses the game's own translated title ("Attack", "Buff"...) so it works in every
    // language. IntentTitle is protected, so Traverse (Harmony's reflection helper)
    // reads it for us. Falls back to the enum name if that ever changes.
    private static string GetIntentName(AbstractIntent intent) {
        try {
            LocString? title = Traverse.Create(intent).Property("IntentTitle").GetValue<LocString>();
            string? text = title?.GetFormattedText();
            if (!string.IsNullOrWhiteSpace(text)) {
                return text;
            }
        } catch (Exception) {
            // Missing translation or renamed property: use the fallback below.
        }
        return intent.IntentType.ToString();
    }
}
