using System.Collections;
using AccessibilityPack.AccessibilityPackCode.UI;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

namespace AccessibilityPack.AccessibilityPackCode.Patches;

// Adds an "Accessibility" tab to the game's Settings screen.
//
// How the game's tabs work (NSettingsTabManager._Ready):
// - The tab buttons (General, Graphics, Sound, Input) are child nodes found by name.
// - Each button is stored with the page it shows in a private dictionary "_tabs".
// - Clicking a tab calls the private method SwitchTabTo, which hides every page
//   except the selected one. Tab-left/right hotkeys walk the same dictionary.
// So we copy an existing tab button and page, put our controls in the page, and add
// the pair to "_tabs"; the game then treats it like its own tab.
//
// Works alongside the ModConfig mod, which adds a "Mods" tab the same way but later
// (after _Ready finishes), placing its tab after ours.
[HarmonyPatch(typeof(NSettingsTabManager), nameof(NSettingsTabManager._Ready))]
public static class SettingsTabPatch {
    private const string TabName = "AccessibilityTab";
    private const string PageName = "AccessibilitySettings";

    public static void Postfix(NSettingsTabManager __instance) {
        // An exception here would land inside the game's own _Ready and could break the
        // whole Settings screen, so any failure only skips our tab and logs why.
        try {
            AddTab(__instance);
        } catch (Exception e) {
            MainFile.Logger.Error($"Settings tab: could not add the Accessibility tab: {e.GetBaseException().Message}");
        }
    }

    private static void AddTab(NSettingsTabManager manager) {
        if (manager.GetNodeOrNull(TabName) != null) {
            return;
        }
        // The game's private tab -> page dictionary. Traverse is Harmony's helper for
        // reading private fields.
        IDictionary? tabs = Traverse.Create(manager).Field("_tabs").GetValue() as IDictionary;
        if (tabs == null || tabs.Count < 2) {
            MainFile.Logger.Warn("Settings tab: couldn't read the game's tab list; skipping the Accessibility tab.");
            return;
        }
        if (UiDump.Enabled) {
            UiDump.Write("tab manager", manager, 2);
            foreach (DictionaryEntry entry in tabs) {
                UiDump.Write($"page {((Node)entry.Value!).Name}", (Node)entry.Value!, 12);
            }
        }
        List<NSettingsTab> existingTabs = tabs.Keys.Cast<NSettingsTab>().ToList();
        NSettingsTab templateTab = existingTabs[existingTabs.Count - 1];
        NSettingsPanel templatePage = (NSettingsPanel)tabs[existingTabs[0]]!;

        NSettingsTab tab = CreateTab(templateTab);
        manager.AddChild(tab);
        tab.SetLabel("Accessibility");
        tab.Deselect();
        PositionAfter(tab, existingTabs);

        List<Node> gamePages = tabs.Values.Cast<Node>().ToList();
        NSettingsPanel page = CreatePage(templatePage, gamePages, out Action refresh);
        templatePage.GetParent().AddChild(page);
        if (UiDump.Enabled) {
            UiDump.Write("our page", page, 8);
        }

        tabs.Add(tab, page);
        // The page works out its own height once, when it first appears in the scene
        // (NSettingsPanel.RefreshSize), and the Settings screen scrolls by that height.
        // Our wrapped text only gets its real height later, when the hidden page is
        // first laid out, so measure again whenever the content's height changes.
        VBoxContainer pageContent = page.GetNode<VBoxContainer>("VBoxContainer");
        pageContent.MinimumSizeChanged += () => {
            if (page.IsInsideTree()) {
                page.CallDeferred(NSettingsPanel.MethodName.RefreshSize);
            }
        };
        // Clicking our tab runs the game's own (private) SwitchTabTo, like the other tabs.
        tab.Connect(NClickableControl.SignalName.Released, Callable.From<NClickableControl>(clicked => {
            Traverse.Create(manager).Method("SwitchTabTo", new object[] { tab }).GetValue();
        }));
        // Show current values whenever the page appears (the F10 pop-up may have
        // changed them).
        page.VisibilityChanged += () => {
            if (page.Visible) {
                refresh();
            }
        };
    }

    // Copy of an existing tab button. Duplicate copies the node and its children,
    // keeping the game's script on it (flags: groups + scripts + use instantiation).
    private static NSettingsTab CreateTab(NSettingsTab template) {
        int flags = (int)(Node.DuplicateFlags.Groups | Node.DuplicateFlags.Scripts | Node.DuplicateFlags.UseInstantiation);
        NSettingsTab tab = (NSettingsTab)template.Duplicate(flags);
        tab.Name = TabName;
        // The tab's hover glow is a shader setting. Duplicate shares the shader's
        // settings object with the original, so hovering one tab would light up both.
        // Give our copy its own.
        TextureRect? image = tab.GetNodeOrNull<TextureRect>("TabImage");
        if (image?.Material is ShaderMaterial shader) {
            image.Material = (ShaderMaterial)shader.Duplicate();
        }
        return tab;
    }

    // Copy of an existing settings page, emptied, with our controls inside.
    // Copying keeps the game's page size, position and scrolling behaviour.
    // "refresh" is set to the function that re-reads the settings into the controls.
    private static NSettingsPanel CreatePage(NSettingsPanel template, List<Node> gamePages, out Action refresh) {
        int flags = (int)(Node.DuplicateFlags.Groups | Node.DuplicateFlags.Scripts | Node.DuplicateFlags.UseInstantiation);
        NSettingsPanel page = (NSettingsPanel)template.Duplicate(flags);
        page.Name = PageName;
        page.Visible = false;

        // NSettingsPanel expects its content in a child called "VBoxContainer".
        // Delete everything else the copied page had: the game's settings rows inside
        // that list, AND extras placed outside it (the General page's language dropdown
        // floats over the page as its own child). Nodes not in the scene tree yet can be
        // deleted right away with Free().
        VBoxContainer content = page.GetNode<VBoxContainer>("VBoxContainer");
        foreach (Node child in page.GetChildren()) {
            if (child != content) {
                page.RemoveChild(child);
                child.Free();
            }
        }
        FreeChildren(content);

        // Preferred: copies of the game's own widgets. If the game changed and a
        // widget can't be found or copied, fall back to plain Godot controls.
        try {
            GameStyledView styled = new GameStyledView(new GameWidgetFactory(gamePages), content);
            refresh = styled.Refresh;
            return page;
        } catch (Exception e) {
            MainFile.Logger.Warn($"Settings tab: using plain controls, couldn't copy the game's widgets: {e.GetBaseException().Message}");
            FreeChildren(content);
        }
        SettingsView view = new SettingsView(26);
        content.AddChild(view.Root);
        refresh = view.Refresh;
        return page;
    }

    private static void FreeChildren(Node node) {
        foreach (Node child in node.GetChildren()) {
            node.RemoveChild(child);
            child.Free();
        }
    }

    // Tab buttons are placed by hand in the game's scene (not in a container), so we
    // place ours one "tab spacing" to the right of the last tab. If that runs past the
    // edge of the tab bar, spread all tabs evenly instead.
    private static void PositionAfter(NSettingsTab tab, List<NSettingsTab> existing) {
        float spacing = existing[1].Position.X - existing[0].Position.X;
        NSettingsTab last = existing[existing.Count - 1];
        tab.Size = existing[0].Size;
        tab.Position = new Vector2(last.Position.X + spacing, last.Position.Y);

        Control? bar = tab.GetParent() as Control;
        if (bar == null || bar.Size.X <= 0 || tab.Position.X + tab.Size.X <= bar.Size.X) {
            return;
        }
        int count = existing.Count + 1;
        float slot = bar.Size.X / count;
        float margin = (slot - tab.Size.X) / 2f;
        for (int i = 0; i < existing.Count; i++) {
            existing[i].Position = new Vector2(margin + slot * i, existing[i].Position.Y);
        }
        tab.Position = new Vector2(margin + slot * existing.Count, existing[0].Position.Y);
    }
}
