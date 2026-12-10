using Godot;
using AccessibilityPack.AccessibilityPackCode.Config;

namespace AccessibilityPack.AccessibilityPackCode.UI;

// The pop-up version of the settings (F10 anywhere, or the button on the mod list).
// It's a SettingsView inside a window-like panel, drawn on a CanvasLayer:
// a CanvasLayer draws its children on top of the game; a higher Layer = more on top.
public static class SettingsPanel {
    private static CanvasLayer? _layer;
    private static SettingsView? _view;

    public static bool IsOpen {
        get { return _layer != null && GodotObject.IsInstanceValid(_layer) && _layer.Visible; }
    }

    public static bool IsCapturingKey {
        get { return IsOpen && _view != null && _view.IsCapturingKey; }
    }

    public static void Open() {
        if (_layer == null || !GodotObject.IsInstanceValid(_layer)) {
            Build();
        }
        _view!.Refresh();
        _layer!.Visible = true;
        // Deferred = "do it next frame", after the panel is actually in the scene tree.
        _view.FirstFocus.CallDeferred(Control.MethodName.GrabFocus);
    }

    public static void Close() {
        _view?.CancelCapture();
        if (_layer != null && GodotObject.IsInstanceValid(_layer)) {
            _layer.Visible = false;
        }
        ConfigStore.Save();
    }

    private static void Build() {
        _layer = new CanvasLayer();
        _layer.Name = "AccessibilityPackSettings";
        _layer.Layer = 120;

        // Dark backdrop that also blocks clicks from reaching the game underneath.
        ColorRect backdrop = new ColorRect();
        backdrop.Color = new Color(0f, 0f, 0f, 0.75f);
        backdrop.MouseFilter = Control.MouseFilterEnum.Stop;
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(backdrop);

        CenterContainer center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        center.MouseFilter = Control.MouseFilterEnum.Ignore;
        _layer.AddChild(center);

        PanelContainer panel = new PanelContainer();
        panel.CustomMinimumSize = new Vector2(1000, 780);
        StyleBoxFlat background = new StyleBoxFlat();
        background.BgColor = new Color(0.07f, 0.08f, 0.11f, 0.98f);
        background.BorderColor = new Color(0.69f, 0.97f, 1f, 0.6f);
        background.SetBorderWidthAll(2);
        background.SetCornerRadiusAll(10);
        background.SetContentMarginAll(24);
        panel.AddThemeStyleboxOverride("panel", background);
        center.AddChild(panel);

        VBoxContainer outer = new VBoxContainer();
        outer.AddThemeConstantOverride("separation", 12);
        panel.AddChild(outer);

        Label title = new Label();
        title.Text = "Accessibility Pack";
        title.AddThemeFontSizeOverride("font_size", 34);
        outer.AddChild(title);

        ScrollContainer scroll = new ScrollContainer();
        scroll.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
        outer.AddChild(scroll);

        _view = new SettingsView(22);
        scroll.AddChild(_view.Root);

        Button close = new Button();
        close.Text = "Close (Esc)";
        close.AddThemeFontSizeOverride("font_size", 22);
        close.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        close.Pressed += Close;
        outer.AddChild(close);

        // Add to the game's root node. Deferred, because we may be inside the game's
        // input handling right now, and Godot dislikes changing the tree mid-callback.
        SceneTree? tree = Engine.GetMainLoop() as SceneTree;
        tree?.Root.CallDeferred(Node.MethodName.AddChild, _layer);
    }
}
