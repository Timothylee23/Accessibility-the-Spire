using AccessibilityPack.AccessibilityPackCode.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Vfx;

namespace AccessibilityPack.AccessibilityPackCode.Patches;

// Two ways of making text bigger, picked per spot:
// 1. Font-size limits (card text). The game's labels pick the biggest font that still
//    fits their box, between MinFontSize and MaxFontSize. Raising those limits makes
//    text bigger *when there is room*; it never spills off the card.
// 2. Node scale (tooltips, combat numbers). Draws the whole label bigger, box included.
//    Always visible, but can overlap nearby things at large values.
public static class TextScaler {
    private const string OrigMaxKey = "ap_orig_max_font";
    private const string OrigMinKey = "ap_orig_min_font";
    private const string OrigScaleKey = "ap_orig_scale";

    public static void ScaleFontLimits(MegaRichTextLabel? label, float scale) {
        if (label == null || !GodotObject.IsInstanceValid(label)) {
            return;
        }
        // Remember the game's own limits on the node ("meta" = custom data on a Godot
        // node), so changing the setting later scales from the original, not from our
        // last value.
        if (!label.HasMeta(OrigMaxKey)) {
            label.SetMeta(OrigMaxKey, label.MaxFontSize);
            label.SetMeta(OrigMinKey, label.MinFontSize);
        }
        int max = (int)Math.Round(label.GetMeta(OrigMaxKey).AsInt32() * scale);
        int min = (int)Math.Round(label.GetMeta(OrigMinKey).AsInt32() * scale);
        if (max == label.MaxFontSize && min == label.MinFontSize) {
            return;
        }
        label.MaxFontSize = max;
        label.MinFontSize = min;
        // At runtime the setters above don't re-fit the text, so ask for it the same way
        // the game's own SetTextAutoSize does: flag it, then call AdjustFontSize next frame.
        Traverse.Create(label).Field("_needsResize").SetValue(true);
        label.CallDeferred("AdjustFontSize");
    }

    // Scales around the node's center so numbers grow in place instead of drifting.
    public static void ScaleNode(Control? control, float scale) {
        if (control == null || !GodotObject.IsInstanceValid(control)) {
            return;
        }
        if (!control.HasMeta(OrigScaleKey)) {
            control.SetMeta(OrigScaleKey, control.Scale);
        }
        Vector2 original = control.GetMeta(OrigScaleKey).AsVector2();
        control.PivotOffset = control.Size / 2f;
        control.Scale = original * scale;
    }
}

// ---- Card text ----

// UpdateVisuals refreshes a card's text, cost and frame whenever it's shown.
[HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
public static class CardTextScalePatch {
    public static void Postfix(MegaRichTextLabel ____descriptionLabel) {
        TextScaler.ScaleFontLimits(____descriptionLabel, ConfigStore.Current.CardTextScale);
    }
}

// ---- Tooltips ----

// Init builds the tooltip boxes; we scale their container.
[HarmonyPatch(typeof(NHoverTipSet), "Init")]
public static class TooltipScalePatch {
    public static void Postfix(VFlowContainer ____textHoverTipContainer) {
        if (____textHoverTipContainer == null) {
            return;
        }
        // Scale from the top-left corner: the game positions tooltips by that corner.
        float scale = ConfigStore.Current.TooltipScale;
        ____textHoverTipContainer.Scale = new Vector2(scale, scale);
    }
}

// The game keeps tooltips on screen using their *unscaled* size. After it does that,
// we push a scaled tooltip back inside the screen edges using its real drawn size.
[HarmonyPatch(typeof(NHoverTipSet), "CorrectVerticalOverflow")]
public static class TooltipVerticalOverflowPatch {
    public static void Postfix(VFlowContainer ____textHoverTipContainer) {
        TooltipBounds.Clamp(____textHoverTipContainer);
    }
}

[HarmonyPatch(typeof(NHoverTipSet), "CorrectHorizontalOverflow")]
public static class TooltipHorizontalOverflowPatch {
    public static void Postfix(VFlowContainer ____textHoverTipContainer) {
        TooltipBounds.Clamp(____textHoverTipContainer);
    }
}

public static class TooltipBounds {
    public static void Clamp(Control? box) {
        if (box == null || !GodotObject.IsInstanceValid(box) || box.Scale.X <= 1.0f) {
            return;
        }
        Vector2 screen = box.GetViewportRect().Size;
        Vector2 drawn = box.Size * box.Scale;
        Vector2 pos = box.GlobalPosition;
        float x = Math.Max(0f, Math.Min(pos.X, screen.X - drawn.X));
        float y = Math.Max(0f, Math.Min(pos.Y, screen.Y - drawn.Y));
        if (x != pos.X || y != pos.Y) {
            box.GlobalPosition = new Vector2(x, y);
        }
    }
}

// ---- Combat numbers ----

[HarmonyPatch(typeof(NHealthBar), "RefreshText")]
public static class HpNumberScalePatch {
    public static void Postfix(MegaLabel ____hpLabel) {
        TextScaler.ScaleNode(____hpLabel, ConfigStore.Current.CombatNumberScale);
    }
}

[HarmonyPatch(typeof(NHealthBar), "RefreshBlockUi")]
public static class BlockNumberScalePatch {
    public static void Postfix(MegaLabel ____blockLabel) {
        TextScaler.ScaleNode(____blockLabel, ConfigStore.Current.CombatNumberScale);
    }
}

[HarmonyPatch(typeof(NEnergyCounter), "RefreshLabel")]
public static class EnergyNumberScalePatch {
    public static void Postfix(MegaLabel ____label) {
        TextScaler.ScaleNode(____label, ConfigStore.Current.CombatNumberScale);
    }
}

[HarmonyPatch(typeof(NPower), "RefreshAmount")]
public static class PowerNumberScalePatch {
    public static void Postfix(MegaLabel ____amountLabel) {
        TextScaler.ScaleNode(____amountLabel, ConfigStore.Current.CombatNumberScale);
    }
}

// Enemy intent damage number ("12" or "5x3").
[HarmonyPatch(typeof(NIntent), "UpdateVisuals")]
public static class IntentNumberScalePatch {
    public static void Postfix(MegaRichTextLabel ____valueLabel) {
        TextScaler.ScaleNode(____valueLabel, ConfigStore.Current.CombatNumberScale);
    }
}

// Floating damage / heal numbers. The game gives their label a random 1.2-1.3 scale in
// _Ready (which runs once per number), so we multiply on top of that.
[HarmonyPatch(typeof(NDamageNumVfx), nameof(NDamageNumVfx._Ready))]
public static class DamageNumberScalePatch {
    public static void Postfix(NDamageNumVfx __instance) {
        MegaLabel? label = __instance.GetNodeOrNull<MegaLabel>("Label");
        if (label != null) {
            label.Scale *= ConfigStore.Current.CombatNumberScale;
        }
    }
}

[HarmonyPatch(typeof(NHealNumVfx), nameof(NHealNumVfx._Ready))]
public static class HealNumberScalePatch {
    public static void Postfix(NHealNumVfx __instance) {
        MegaLabel? label = __instance.GetNodeOrNull<MegaLabel>("Label");
        if (label != null) {
            label.Scale *= ConfigStore.Current.CombatNumberScale;
        }
    }
}
