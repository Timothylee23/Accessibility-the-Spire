using System.Reflection;
using AccessibilityPack.AccessibilityPackCode.ColorBlind;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.RichTextTags;

namespace AccessibilityPack.AccessibilityPackCode.Patches;

// HOW THESE PATCHES WORK
// [HarmonyPatch(typeof(X), "Method")] says "attach to X.Method".
// A method named Postfix runs right AFTER the game's method finishes, every time.
// Parameters are filled in by Harmony by name:
//   __instance      = the object the game method ran on ("this")
//   ____someField   = the private field "_someField" of that object
//                     (three underscores + the field's own name, which starts with "_")
// Method names in quotes are private game methods; if a game update renames one,
// MainFile logs which patch failed and the rest of the mod keeps working.
//
// Each postfix lets the game pick its color first, then swaps it via ColorRemap.
// With palette "Off", ColorRemap returns colors unchanged.

// Card energy cost number: green = cheaper, red = can't afford, blue = costs more.
[HarmonyPatch(typeof(NCard), "UpdateEnergyCostColor")]
public static class CardEnergyCostColorPatch {
    public static void Postfix(MegaLabel ____energyLabel) {
        ColorRemap.RemapFontColors(____energyLabel);
    }
}

// Same for the star cost (the second resource some characters use).
[HarmonyPatch(typeof(NCard), "UpdateStarCostColor")]
public static class CardStarCostColorPatch {
    public static void Postfix(MegaLabel ____starLabel) {
        ColorRemap.RemapFontColors(____starLabel);
    }
}

// Upgraded cards get a green title.
[HarmonyPatch(typeof(NCard), "UpdateTitleLabel")]
public static class CardTitleColorPatch {
    public static void Postfix(MegaLabel ____titleLabel) {
        ColorRemap.RemapFontColors(____titleLabel);
    }
}

// [green]...[/green] in card/tooltip text (e.g. upgraded numbers). The game calls this
// once per character per frame, so the postfix is kept to a single cheap call.
[HarmonyPatch(typeof(RichTextGreen), nameof(RichTextGreen._ProcessCustomFX))]
public static class RichTextGreenPatch {
    public static void Postfix(CharFXTransform charFx) {
        charFx.Color = ColorRemap.Remap(charFx.Color);
    }
}

// [red]...[/red] in text.
[HarmonyPatch(typeof(RichTextRed), nameof(RichTextRed._ProcessCustomFX))]
public static class RichTextRedPatch {
    public static void Postfix(CharFXTransform charFx) {
        charFx.Color = ColorRemap.Remap(charFx.Color);
    }
}

// [gold] keeps text green when it is already green (it checks for StsColors.green).
// After our recolor the text is no longer that exact green, so we repeat the check
// with the palette's color. A Prefix runs BEFORE the game method; __state carries a
// value from our Prefix to our Postfix. The Prefix returns nothing, so the game
// method always still runs.
[HarmonyPatch(typeof(RichTextGold), nameof(RichTextGold._ProcessCustomFX))]
public static class RichTextGoldPatch {
    public static void Prefix(CharFXTransform charFx, out bool __state) {
        Palette? p = ColorRemap.Active;
        __state = p != null && charFx.Color == p.Positive;
    }

    public static void Postfix(CharFXTransform charFx, bool __state) {
        if (__state) {
            charFx.Color = ColorRemap.Active!.Positive;
        }
    }
}

// The power name that pops up when a buff (green) or debuff (red) is applied.
// StartVfx is async: our postfix runs when it reaches its first "await", which is
// after the color has been set.
[HarmonyPatch(typeof(NPowerAppliedVfx), "StartVfx")]
public static class PowerAppliedColorPatch {
    public static void Postfix(MegaLabel ____powerField) {
        ColorRemap.RemapModulate(____powerField);
    }
}

// The stack number on a power icon (red for debuffs).
[HarmonyPatch(typeof(NPower), "RefreshAmount")]
public static class PowerAmountColorPatch {
    public static void Postfix(MegaLabel ____amountLabel) {
        ColorRemap.RemapFontColors(____amountLabel);
    }
}

// Energy orb number turns red at 0.
[HarmonyPatch(typeof(NEnergyCounter), "RefreshLabel")]
public static class EnergyCounterColorPatch {
    public static void Postfix(MegaLabel ____label) {
        ColorRemap.RemapFontColors(____label);
    }
}

// Star counter turns red at 0.
[HarmonyPatch(typeof(NStarCounter), "SetStarCountText")]
public static class StarCounterColorPatch {
    public static void Postfix(MegaRichTextLabel ____label) {
        ColorRemap.RemapFontColors(____label);
    }
}

// Energy number in the multiplayer player list.
[HarmonyPatch(typeof(NMultiplayerPlayerState), "RefreshCombatValues")]
public static class MultiplayerEnergyColorPatch {
    public static void Postfix(MegaLabel ____energyCount) {
        ColorRemap.RemapFontColors(____energyCount);
    }
}

// HP text: green when poison will kill, pink when doom will kill.
[HarmonyPatch(typeof(NHealthBar), "RefreshText")]
public static class HealthTextColorPatch {
    public static void Postfix(MegaLabel ____hpLabel) {
        ColorRemap.RemapFontColors(____hpLabel);
    }
}

// Targeting arrow: red over enemies, green over allies.
[HarmonyPatch(typeof(NTargetingArrow), nameof(NTargetingArrow.SetHighlightingOn))]
public static class TargetingArrowColorPatch {
    public static void Postfix(NTargetingArrow __instance) {
        ColorRemap.RemapModulate(__instance);
    }
}

// "End turn" label turns red on hover while you still have playable cards.
[HarmonyPatch(typeof(NEndTurnButton), "OnFocus")]
public static class EndTurnColorPatch {
    public static void Postfix(MegaLabel ____label) {
        ColorRemap.RemapModulate(____label);
    }
}

// Shop prices: red = not enough gold, green = on sale.
// TargetMethods lets one patch class attach to several methods.
[HarmonyPatch]
public static class ShopPriceColorPatch {
    public static IEnumerable<MethodBase> TargetMethods() {
        yield return AccessTools.Method(typeof(NMerchantCard), "UpdateVisual");
        yield return AccessTools.Method(typeof(NMerchantCardRemoval), "UpdateVisual");
        yield return AccessTools.Method(typeof(NMerchantPotion), "UpdateVisual");
        yield return AccessTools.Method(typeof(NMerchantRelic), "UpdateVisual");
    }

    public static void Postfix(MegaLabel ____costLabel) {
        ColorRemap.RemapModulate(____costLabel);
    }
}
