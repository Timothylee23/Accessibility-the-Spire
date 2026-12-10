using AccessibilityPack.AccessibilityPackCode.ColorBlind;
using AccessibilityPack.AccessibilityPackCode.Config;
using AccessibilityPack.AccessibilityPackCode.Keybinds;
using Godot;

namespace AccessibilityPack.AccessibilityPackCode.UI;

// The in-game settings screen, built entirely in code from standard Godot controls.
// Open it from Settings > Mods > Accessibility Pack > "Accessibility settings",
// or from anywhere with the hotkey (F10 by default).
//
// GODOT BASICS USED HERE
// - Everything on screen is a "node" in a tree. Controls (Label, Button, HSlider...)
//   are nodes for UI. Containers (VBoxContainer = vertical list, HBoxContainer = row)
//   lay out their children automatically.
// - A CanvasLayer draws its children on top of the game; a higher Layer = more on top.
// - Signals are Godot's events. In C# they look like normal events:
//   button.Pressed += OnClick;
//
// Every change is applied and saved immediately. Things the game has already drawn pick
// up the change the next time the game refreshes them (e.g. next turn, next hover).
public static class SettingsPanel {
    private const int FontSize = 22;
    private const int SliderWidth = 320;

    private static CanvasLayer? _layer;
    private static Control? _firstFocus;
    private static Label? _status;
    private static HBoxContainer? _previewRow;
    private static readonly Dictionary<string, Button> _altButtons = new Dictionary<string, Button>();
    private static readonly Dictionary<string, Label> _primaryLabels = new Dictionary<string, Label>();

    // Which action is waiting for a key press, if any.
    private static string? _capturingId;

    public static bool IsOpen {
        get { return _layer != null && GodotObject.IsInstanceValid(_layer) && _layer.Visible; }
    }

    public static bool IsCapturingKey {
        get { return _capturingId != null; }
    }

    public static void Toggle() {
        if (IsOpen) {
            Close();
        } else {
            Open();
        }
    }

    public static void Open() {
        if (_layer == null || !GodotObject.IsInstanceValid(_layer)) {
            Build();
        }
        RefreshKeyRows();
        SetStatus("");
        _layer!.Visible = true;
        // Give keyboard/controller users a starting point. Deferred = "do it next frame",
        // after the panel is actually in the scene tree.
        _firstFocus?.CallDeferred(Control.MethodName.GrabFocus);
    }

    public static void Close() {
        CancelCapture();
        if (_layer != null && GodotObject.IsInstanceValid(_layer)) {
            _layer.Visible = false;
        }
        ConfigStore.Save();
    }

    // ---------- building the UI ----------

    private static void Build() {
        _altButtons.Clear();
        _primaryLabels.Clear();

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
        // A Theme set here applies to every control inside: one place for the font size.
        Theme theme = new Theme();
        theme.DefaultFontSize = FontSize;
        center.Theme = theme;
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

        VBoxContainer body = new VBoxContainer();
        body.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        body.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(body);

        BuildColorSection(body);
        BuildTextSection(body);
        BuildKeySection(body);

        _status = new Label();
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _status.AddThemeColorOverride("font_color", new Color("FFD23F"));
        outer.AddChild(_status);

        HBoxContainer buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 16);
        buttons.Alignment = BoxContainer.AlignmentMode.End;
        outer.AddChild(buttons);

        Button reset = new Button();
        reset.Text = "Reset to defaults";
        reset.Pressed += OnResetPressed;
        buttons.AddChild(reset);

        Button close = new Button();
        close.Text = "Close (Esc)";
        close.Pressed += Close;
        buttons.AddChild(close);

        // Add to the game's root node. Deferred, because we may be inside the game's
        // input handling right now, and Godot dislikes changing the tree mid-callback.
        SceneTree? tree = Engine.GetMainLoop() as SceneTree;
        tree?.Root.CallDeferred(Node.MethodName.AddChild, _layer);
    }

    private static void BuildColorSection(VBoxContainer body) {
        body.AddChild(MakeHeader("Colors"));

        OptionButton palette = new OptionButton();
        palette.AddItem("Off (game colors)", (int)PaletteType.Off);
        palette.AddItem("Deuteranopia (red-green)", (int)PaletteType.Deuteranopia);
        palette.AddItem("Protanopia (red-green, dark reds)", (int)PaletteType.Protanopia);
        palette.AddItem("Tritanopia (blue-yellow)", (int)PaletteType.Tritanopia);
        palette.Selected = (int)ConfigStore.Current.Palette;
        palette.ItemSelected += OnPaletteSelected;
        body.AddChild(MakeRow("Colorblind palette", palette));
        _firstFocus = palette;

        // Live preview of the active palette, so the change is visible right away.
        _previewRow = new HBoxContainer();
        _previewRow.AddThemeConstantOverride("separation", 24);
        body.AddChild(_previewRow);
        RefreshPreview();

        CheckBox intents = new CheckBox();
        intents.Text = "Show text under enemy intent icons";
        intents.ButtonPressed = ConfigStore.Current.IntentLabels;
        intents.Toggled += OnIntentLabelsToggled;
        body.AddChild(intents);
    }

    private static void BuildTextSection(VBoxContainer body) {
        body.AddChild(MakeHeader("Text size"));
        body.AddChild(MakeScaleRow("Card text", ConfigStore.Current.CardTextScale, OnCardTextScale));
        body.AddChild(MakeScaleRow("Tooltips", ConfigStore.Current.TooltipScale, OnTooltipScale));
        body.AddChild(MakeScaleRow("Combat numbers", ConfigStore.Current.CombatNumberScale, OnCombatNumberScale));
        body.AddChild(MakeNote("Card text grows only while it still fits on the card. Changes show the next time the game redraws that text."));
    }

    private static void BuildKeySection(VBoxContainer body) {
        body.AddChild(MakeHeader("Extra keys"));
        body.AddChild(MakeNote("The game's own key bindings are in Settings > Input. Here you can add a second key for each action. Click a key box, then press a key (Esc cancels)."));

        GridContainer grid = new GridContainer();
        grid.Columns = 4;
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 6);
        body.AddChild(grid);

        grid.AddChild(MakeNote("Action"));
        grid.AddChild(MakeNote("Game key"));
        grid.AddChild(MakeNote("Extra key"));
        grid.AddChild(new Control());

        foreach (BindableAction bindable in AltKeyBindings.Actions) {
            string id = bindable.Id;

            Label name = new Label();
            name.Text = bindable.DisplayName;
            name.CustomMinimumSize = new Vector2(280, 0);
            grid.AddChild(name);

            Label primary = new Label();
            primary.CustomMinimumSize = new Vector2(160, 0);
            grid.AddChild(primary);
            _primaryLabels[id] = primary;

            Button alt = new Button();
            alt.CustomMinimumSize = new Vector2(220, 0);
            alt.Pressed += () => StartCapture(id);
            // GuiInput fires for key presses while this button has focus, before the
            // button reacts itself, so we can grab the key and stop it there.
            alt.GuiInput += (InputEvent e) => OnAltButtonInput(id, alt, e);
            grid.AddChild(alt);
            _altButtons[id] = alt;

            Button clear = new Button();
            clear.Text = "Clear";
            clear.Pressed += () => OnClearAlt(id);
            grid.AddChild(clear);
        }
        RefreshKeyRows();
    }

    // ---------- small UI helpers ----------

    private static Label MakeHeader(string text) {
        Label label = new Label();
        label.Text = text;
        label.AddThemeFontSizeOverride("font_size", 28);
        label.AddThemeColorOverride("font_color", new Color("EFC851"));
        return label;
    }

    private static Label MakeNote(string text) {
        Label label = new Label();
        label.Text = text;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(0, 0);
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        label.AddThemeColorOverride("font_color", new Color(0.75f, 0.75f, 0.75f));
        return label;
    }

    private static HBoxContainer MakeRow(string labelText, Control control) {
        HBoxContainer row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        Label label = new Label();
        label.Text = labelText;
        label.CustomMinimumSize = new Vector2(280, 0);
        row.AddChild(label);
        row.AddChild(control);
        return row;
    }

    private static HBoxContainer MakeScaleRow(string labelText, float value, Action<float> onChanged) {
        HSlider slider = new HSlider();
        slider.MinValue = AccessibilityConfig.MinScale;
        slider.MaxValue = AccessibilityConfig.MaxScale;
        slider.Step = 0.05;
        slider.Value = value;
        slider.CustomMinimumSize = new Vector2(SliderWidth, 32);

        Label percent = new Label();
        percent.Text = FormatPercent(value);
        percent.CustomMinimumSize = new Vector2(80, 0);

        slider.ValueChanged += (double newValue) => {
            percent.Text = FormatPercent((float)newValue);
            onChanged((float)newValue);
        };

        HBoxContainer row = MakeRow(labelText, slider);
        row.AddChild(percent);
        return row;
    }

    private static string FormatPercent(float value) {
        return $"{Math.Round(value * 100)}%";
    }

    private static void SetStatus(string text) {
        if (_status != null && GodotObject.IsInstanceValid(_status)) {
            _status.Text = text;
        }
    }

    private static void RefreshPreview() {
        if (_previewRow == null || !GodotObject.IsInstanceValid(_previewRow)) {
            return;
        }
        foreach (Node child in _previewRow.GetChildren()) {
            child.QueueFree();
        }
        // Shows the colors exactly as the patches will produce them.
        AddSwatch("Cheaper / buff", ColorRemap.Remap(MegaCrit.Sts2.Core.Helpers.StsColors.green));
        AddSwatch("Can't afford / debuff", ColorRemap.Remap(MegaCrit.Sts2.Core.Helpers.StsColors.red));
        AddSwatch("Costs more", ColorRemap.Remap(MegaCrit.Sts2.Core.Helpers.StsColors.energyBlue));
    }

    private static void AddSwatch(string text, Color color) {
        Label swatch = new Label();
        swatch.Text = text;
        swatch.AddThemeColorOverride("font_color", color);
        swatch.AddThemeConstantOverride("outline_size", 6);
        swatch.AddThemeColorOverride("font_outline_color", Colors.Black);
        _previewRow!.AddChild(swatch);
    }

    private static void RefreshKeyRows() {
        foreach (BindableAction bindable in AltKeyBindings.Actions) {
            string id = bindable.Id;
            if (_primaryLabels.TryGetValue(id, out Label? primary) && GodotObject.IsInstanceValid(primary)) {
                primary.Text = AltKeyBindings.KeyName(AltKeyBindings.GetPrimaryKey(bindable.Action));
            }
            if (_altButtons.TryGetValue(id, out Button? alt) && GodotObject.IsInstanceValid(alt)) {
                alt.Text = id == _capturingId ? "Press a key..." : AltKeyBindings.KeyName(AltKeyBindings.GetAltKey(id));
            }
        }
    }

    // ---------- handlers ----------

    private static void OnPaletteSelected(long index) {
        ConfigStore.Current.Palette = (PaletteType)(int)index;
        ConfigStore.Save();
        RefreshPreview();
    }

    private static void OnIntentLabelsToggled(bool on) {
        ConfigStore.Current.IntentLabels = on;
        ConfigStore.Save();
    }

    private static void OnCardTextScale(float value) {
        ConfigStore.Current.CardTextScale = value;
        ConfigStore.Save();
    }

    private static void OnTooltipScale(float value) {
        ConfigStore.Current.TooltipScale = value;
        ConfigStore.Save();
    }

    private static void OnCombatNumberScale(float value) {
        ConfigStore.Current.CombatNumberScale = value;
        ConfigStore.Save();
    }

    private static void OnResetPressed() {
        ConfigStore.ResetToDefaults();
        // Simplest way to show default values everywhere: rebuild the panel.
        bool wasOpen = IsOpen;
        if (_layer != null && GodotObject.IsInstanceValid(_layer)) {
            _layer.QueueFree();
        }
        _layer = null;
        _capturingId = null;
        if (wasOpen) {
            Open();
        }
        SetStatus("Settings reset to defaults.");
    }

    private static void StartCapture(string id) {
        CancelCapture();
        _capturingId = id;
        RefreshKeyRows();
        SetStatus("Press a key to use as the extra key. Esc cancels.");
    }

    private static void CancelCapture() {
        if (_capturingId == null) {
            return;
        }
        _capturingId = null;
        RefreshKeyRows();
        SetStatus("");
    }

    private static void OnAltButtonInput(string id, Button button, InputEvent e) {
        if (_capturingId != id) {
            return;
        }
        if (e is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.IsEcho()) {
            return;
        }
        // Stop this key press here: the button and the game never see it.
        button.AcceptEvent();

        Key key = keyEvent.Keycode;
        if (key == Key.Escape) {
            CancelCapture();
            return;
        }
        string? problem = AltKeyBindings.Validate(id, key);
        if (problem != null) {
            SetStatus(problem + " Try another key, or press Esc.");
            return;
        }
        AltKeyBindings.SetAltKey(id, key);
        _capturingId = null;
        RefreshKeyRows();
        SetStatus("");
    }

    private static void OnClearAlt(string id) {
        CancelCapture();
        AltKeyBindings.SetAltKey(id, Key.None);
        RefreshKeyRows();
    }
}
