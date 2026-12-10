using AccessibilityPack.AccessibilityPackCode.ColorBlind;
using AccessibilityPack.AccessibilityPackCode.Config;
using AccessibilityPack.AccessibilityPackCode.Keybinds;
using Godot;
using MegaCrit.Sts2.Core.Helpers;

namespace AccessibilityPack.AccessibilityPackCode.UI;

// All of the mod's settings controls, built from standard Godot controls.
// Used in two places: the "Accessibility" tab in the game's Settings screen, and the
// F10 pop-up panel. Each place makes its own SettingsView, so each copy keeps its own
// widgets and state; both read and write the same ConfigStore.Current.
//
// GODOT BASICS USED HERE
// - Everything on screen is a "node" in a tree. Controls (Label, Button, HSlider...)
//   are nodes for UI. Containers (VBoxContainer = vertical list, HBoxContainer = row,
//   GridContainer = table) lay out their children automatically.
// - Signals are Godot's events. In C# they look like normal events:
//   button.Pressed += OnClick;
public class SettingsView {
    private const int SliderWidth = 320;

    // The top node of this view; the owner adds it to its own panel.
    public VBoxContainer Root { get; }

    // First control, for keyboard/controller users to start from.
    public Control FirstFocus { get; private set; }

    public bool IsCapturingKey {
        get { return _capturingId != null; }
    }

    private readonly OptionButton _palette;
    private readonly CheckBox _intentLabels;
    private readonly List<(HSlider Slider, Label Percent, Func<float> Get)> _sliders = new List<(HSlider, Label, Func<float>)>();
    private readonly HBoxContainer _previewRow;
    private readonly Label _status;
    private readonly Dictionary<string, Button> _altButtons = new Dictionary<string, Button>();
    private readonly Dictionary<string, Label> _primaryLabels = new Dictionary<string, Label>();

    // Which action is waiting for a key press, if any.
    private string? _capturingId;

    public SettingsView(int fontSize) {
        Root = new VBoxContainer();
        Root.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Root.AddThemeConstantOverride("separation", 10);
        // A Theme set here applies to every control inside: one place for the font size.
        Theme theme = new Theme();
        theme.DefaultFontSize = fontSize;
        Root.Theme = theme;

        // ---- Colors ----
        Root.AddChild(MakeHeader("Colors"));

        _palette = new OptionButton();
        _palette.AddItem("Off (game colors)", (int)PaletteType.Off);
        _palette.AddItem("Deuteranopia (red-green)", (int)PaletteType.Deuteranopia);
        _palette.AddItem("Protanopia (red-green, dark reds)", (int)PaletteType.Protanopia);
        _palette.AddItem("Tritanopia (blue-yellow)", (int)PaletteType.Tritanopia);
        _palette.ItemSelected += OnPaletteSelected;
        Root.AddChild(MakeRow("Colorblind palette", _palette));
        FirstFocus = _palette;

        // Live preview of the active palette, so the change is visible right away.
        _previewRow = new HBoxContainer();
        _previewRow.AddThemeConstantOverride("separation", 24);
        Root.AddChild(_previewRow);

        _intentLabels = new CheckBox();
        _intentLabels.Text = "Show text under enemy intent icons";
        _intentLabels.Toggled += OnIntentLabelsToggled;
        Root.AddChild(_intentLabels);

        // ---- Text size ----
        Root.AddChild(MakeHeader("Text size"));
        Root.AddChild(MakeScaleRow("Card text", () => ConfigStore.Current.CardTextScale, v => ConfigStore.Current.CardTextScale = v));
        Root.AddChild(MakeScaleRow("Tooltips", () => ConfigStore.Current.TooltipScale, v => ConfigStore.Current.TooltipScale = v));
        Root.AddChild(MakeScaleRow("Combat numbers", () => ConfigStore.Current.CombatNumberScale, v => ConfigStore.Current.CombatNumberScale = v));
        Root.AddChild(MakeNote("Card text grows only while it still fits on the card. Changes show the next time the game redraws that text."));

        // ---- Extra keys ----
        Root.AddChild(MakeHeader("Extra keys"));
        Root.AddChild(MakeNote("The game's own key bindings are in Settings > Input. Here you can add a second key for each action. Click a key box, then press a key (Esc cancels, Backspace clears)."));
        Root.AddChild(BuildKeyGrid());

        // ---- Footer ----
        _status = new Label();
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _status.AddThemeColorOverride("font_color", new Color("FFD23F"));
        Root.AddChild(_status);

        Button reset = new Button();
        reset.Text = "Reset to defaults";
        reset.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        reset.Pressed += OnResetPressed;
        Root.AddChild(reset);

        Refresh();
    }

    // Puts the current settings into every control. Called when the view is shown,
    // because the other copy (tab or pop-up) may have changed something meanwhile.
    // The "NoSignal" setters update a control without firing its change event.
    public void Refresh() {
        CancelCapture();
        _palette.Selected = (int)ConfigStore.Current.Palette;
        _intentLabels.SetPressedNoSignal(ConfigStore.Current.IntentLabels);
        foreach ((HSlider slider, Label percent, Func<float> get) in _sliders) {
            slider.SetValueNoSignal(get());
            percent.Text = FormatPercent(get());
        }
        RefreshPreview();
        RefreshKeyRows();
        SetStatus("");
    }

    public void CancelCapture() {
        if (_capturingId == null) {
            return;
        }
        _capturingId = null;
        RefreshKeyRows();
        SetStatus("");
    }

    // ---------- building ----------

    private GridContainer BuildKeyGrid() {
        GridContainer grid = new GridContainer();
        grid.Columns = 4;
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 6);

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
        return grid;
    }

    private static Label MakeHeader(string text) {
        Label label = new Label();
        label.Text = text;
        label.AddThemeFontSizeOverride("font_size", 28);
        label.AddThemeColorOverride("font_color", StsColors.gold);
        return label;
    }

    private static Label MakeNote(string text) {
        Label label = new Label();
        label.Text = text;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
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

    private HBoxContainer MakeScaleRow(string labelText, Func<float> get, Action<float> set) {
        HSlider slider = new HSlider();
        slider.MinValue = AccessibilityConfig.MinScale;
        slider.MaxValue = AccessibilityConfig.MaxScale;
        slider.Step = 0.05;
        slider.CustomMinimumSize = new Vector2(SliderWidth, 32);

        Label percent = new Label();
        percent.CustomMinimumSize = new Vector2(80, 0);

        slider.ValueChanged += (double newValue) => {
            percent.Text = FormatPercent((float)newValue);
            set((float)newValue);
            ConfigStore.Save();
        };
        _sliders.Add((slider, percent, get));

        HBoxContainer row = MakeRow(labelText, slider);
        row.AddChild(percent);
        return row;
    }

    private static string FormatPercent(float value) {
        return $"{Math.Round(value * 100)}%";
    }

    private void SetStatus(string text) {
        if (GodotObject.IsInstanceValid(_status)) {
            _status.Text = text;
        }
    }

    private void RefreshPreview() {
        foreach (Node child in _previewRow.GetChildren()) {
            child.QueueFree();
        }
        // Shows the colors exactly as the patches will produce them.
        AddSwatch("Cheaper / buff", ColorRemap.Remap(StsColors.green));
        AddSwatch("Can't afford / debuff", ColorRemap.Remap(StsColors.red));
        AddSwatch("Costs more", ColorRemap.Remap(StsColors.energyBlue));
    }

    private void AddSwatch(string text, Color color) {
        Label swatch = new Label();
        swatch.Text = text;
        swatch.AddThemeColorOverride("font_color", color);
        swatch.AddThemeConstantOverride("outline_size", 6);
        swatch.AddThemeColorOverride("font_outline_color", Colors.Black);
        _previewRow.AddChild(swatch);
    }

    private void RefreshKeyRows() {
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

    private void OnPaletteSelected(long index) {
        ConfigStore.Current.Palette = (PaletteType)(int)index;
        ConfigStore.Save();
        RefreshPreview();
    }

    private void OnIntentLabelsToggled(bool on) {
        ConfigStore.Current.IntentLabels = on;
        ConfigStore.Save();
    }

    private void OnResetPressed() {
        ConfigStore.ResetToDefaults();
        Refresh();
        SetStatus("Settings reset to defaults.");
    }

    private void StartCapture(string id) {
        CancelCapture();
        _capturingId = id;
        RefreshKeyRows();
        SetStatus("Press a key to use as the extra key. Esc cancels, Backspace clears.");
    }

    private void OnAltButtonInput(string id, Button button, InputEvent e) {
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
        if (key == Key.Backspace || key == Key.Delete) {
            OnClearAlt(id);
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

    private void OnClearAlt(string id) {
        CancelCapture();
        AltKeyBindings.SetAltKey(id, Key.None);
        RefreshKeyRows();
    }
}
