using AccessibilityPack.AccessibilityPackCode.ColorBlind;
using AccessibilityPack.AccessibilityPackCode.Config;
using AccessibilityPack.AccessibilityPackCode.Keybinds;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Helpers;

namespace AccessibilityPack.AccessibilityPackCode.UI;

// The Accessibility tab's contents, built from copies of the game's own settings
// widgets (see GameWidgetFactory), laid out like the game's pages: one row per
// setting with the name on the left and the widget on the right, divider lines
// between rows. Works with mouse, keyboard and controller like the game's own tabs.
//
// The F10 pop-up still uses the plain SettingsView; both read and write the same
// ConfigStore.Current, and each refreshes when shown.
public class GameStyledView {
    private const string Grey = "#8a8a8a";

    private static readonly string[] PaletteNames = {
        "Off",
        "Deuteranopia",
        "Protanopia",
        "Tritanopia"
    };

    private readonly GameWidgetFactory _make;
    private readonly AccessibilityPaginator _palette;
    private readonly MegaRichTextLabel _preview;
    private readonly AccessibilityTickbox _intentLabels;
    private readonly List<(AccessibilitySlider Slider, Func<float> Get)> _sliders = new List<(AccessibilitySlider, Func<float>)>();
    private readonly Dictionary<string, AccessibilityButton> _altButtons = new Dictionary<string, AccessibilityButton>();
    private readonly Dictionary<string, MegaRichTextLabel> _actionLabels = new Dictionary<string, MegaRichTextLabel>();
    private readonly MegaRichTextLabel _status;

    // Which action is waiting for a key press, if any.
    private string? _capturingId;

    // Fills "content" (the page's VBoxContainer). Must run before the page enters the
    // scene tree, so the game's page sees our widgets when it sets up controller
    // navigation.
    public GameStyledView(GameWidgetFactory make, VBoxContainer content) {
        _make = make;

        // ---- Colors ----
        content.AddChild(_make.MakeHeading("Colors"));
        _palette = _make.MakePaginator();
        _palette.SetInitial(PaletteNames, (int)ConfigStore.Current.Palette);
        _palette.Changed = OnPaletteChanged;
        content.AddChild(_make.MakeRow("Colorblind palette", _palette));
        content.AddChild(_make.MakeText(
            $"[color={Grey}]Deuteranopia and Protanopia: red-green color blindness. " +
            $"Tritanopia: blue-yellow color blindness.[/color]"));
        _preview = _make.MakeText("");
        content.AddChild(_preview);
        content.AddChild(_make.MakeDivider());

        _intentLabels = _make.MakeTickbox();
        _intentLabels.SetInitial(ConfigStore.Current.IntentLabels);
        _intentLabels.Changed = OnIntentLabelsChanged;
        content.AddChild(_make.MakeRow("Show text under enemy intent icons", _intentLabels));
        content.AddChild(_make.MakeDivider());

        // ---- Text size ----
        content.AddChild(_make.MakeHeading("Text size"));
        AddScaleRow(content, "Card text", () => ConfigStore.Current.CardTextScale, v => ConfigStore.Current.CardTextScale = v);
        content.AddChild(_make.MakeDivider());
        AddScaleRow(content, "Tooltips", () => ConfigStore.Current.TooltipScale, v => ConfigStore.Current.TooltipScale = v);
        content.AddChild(_make.MakeDivider());
        AddScaleRow(content, "Combat numbers", () => ConfigStore.Current.CombatNumberScale, v => ConfigStore.Current.CombatNumberScale = v);
        content.AddChild(_make.MakeText(
            $"[color={Grey}]Card text grows only while it still fits on the card. " +
            $"Changes show the next time the game redraws that text.[/color]"));
        content.AddChild(_make.MakeDivider());

        // ---- Extra keys ----
        content.AddChild(_make.MakeHeading("Extra keys"));
        content.AddChild(_make.MakeText(
            $"[color={Grey}]Add a second key for an action; the game's own keys are on the Input tab. " +
            $"Select a key box, then press a key. Esc cancels, Backspace clears.[/color]"));
        foreach (BindableAction bindable in AltKeyBindings.Actions) {
            AddKeyRow(content, bindable);
            content.AddChild(_make.MakeDivider());
        }

        // ---- Footer ----
        _status = _make.MakeText("");
        content.AddChild(_status);
        AccessibilityButton reset = _make.MakeButton();
        reset.SetText("Reset");
        reset.Clicked = OnResetPressed;
        content.AddChild(_make.MakeRow("Reset Accessibility settings", reset));

        RefreshPreview();
        RefreshKeyRows();
    }

    // Puts the current settings into every widget. Called when the tab is shown,
    // because the F10 pop-up may have changed something meanwhile.
    public void Refresh() {
        _capturingId = null;
        if (_palette.IsNodeReady()) {
            _palette.ShowIndex((int)ConfigStore.Current.Palette);
        }
        if (_intentLabels.IsNodeReady()) {
            _intentLabels.IsTicked = ConfigStore.Current.IntentLabels;
        }
        foreach ((AccessibilitySlider slider, Func<float> get) in _sliders) {
            if (slider.IsNodeReady()) {
                slider.ShowPercent(ToPercent(get()));
            }
        }
        RefreshPreview();
        RefreshKeyRows();
        SetStatus("");
    }

    // ---------- building ----------

    private void AddScaleRow(VBoxContainer content, string name, Func<float> get, Action<float> set) {
        AccessibilitySlider slider = _make.MakeSlider();
        slider.SetRange(ToPercent(AccessibilityConfig.MinScale), ToPercent(AccessibilityConfig.MaxScale), 5, ToPercent(get()));
        slider.Changed = percent => {
            set(percent / 100f);
            ConfigStore.Save();
        };
        _sliders.Add((slider, get));
        content.AddChild(_make.MakeRow(name, slider));
    }

    private void AddKeyRow(VBoxContainer content, BindableAction bindable) {
        string id = bindable.Id;
        AccessibilityButton button = _make.MakeButton();
        button.Clicked = () => StartCapture(id, button);
        // GuiInput fires for key presses while this button has focus, before the
        // button (and the game) react, so we can grab the key and stop it there.
        button.GuiInput += (InputEvent e) => OnKeyButtonInput(id, button, e);
        _altButtons[id] = button;

        MarginContainer row = _make.MakeRow(bindable.DisplayName, button);
        _actionLabels[id] = row.GetChild<MegaRichTextLabel>(0);
        content.AddChild(row);
    }

    private static int ToPercent(float scale) {
        return (int)Math.Round(scale * 100);
    }

    // ---------- refreshing ----------

    private void RefreshPreview() {
        // Shows the colors exactly as the patches will produce them.
        _preview.Text =
            $"Preview:   {Colored("Cheaper / buff", ColorRemap.Remap(StsColors.green))}" +
            $"     {Colored("Can't afford / debuff", ColorRemap.Remap(StsColors.red))}" +
            $"     {Colored("Costs more", ColorRemap.Remap(StsColors.energyBlue))}";
    }

    private static string Colored(string text, Color color) {
        return $"[color=#{color.ToHtml(false)}]{text}[/color]";
    }

    private void RefreshKeyRows() {
        foreach (BindableAction bindable in AltKeyBindings.Actions) {
            string id = bindable.Id;
            string gameKey = AltKeyBindings.KeyName(AltKeyBindings.GetPrimaryKey(bindable.Action));
            if (_actionLabels.TryGetValue(id, out MegaRichTextLabel? label) && GodotObject.IsInstanceValid(label)) {
                label.Text = $"{bindable.DisplayName} [color={Grey}](game key: {gameKey})[/color]";
            }
            if (_altButtons.TryGetValue(id, out AccessibilityButton? button) && GodotObject.IsInstanceValid(button)) {
                string text;
                if (id == _capturingId) {
                    text = "Press a key...";
                } else {
                    text = AltKeyBindings.KeyName(AltKeyBindings.GetAltKey(id));
                }
                button.SetText(text);
            }
        }
    }

    private void SetStatus(string text) {
        if (GodotObject.IsInstanceValid(_status)) {
            _status.Text = text == "" ? "" : $"[gold]{text}[/gold]";
        }
    }

    // ---------- handlers ----------

    private void OnPaletteChanged(int index) {
        ConfigStore.Current.Palette = (PaletteType)index;
        ConfigStore.Save();
        RefreshPreview();
    }

    private void OnIntentLabelsChanged(bool on) {
        ConfigStore.Current.IntentLabels = on;
        ConfigStore.Save();
    }

    private void OnResetPressed() {
        ConfigStore.ResetToDefaults();
        Refresh();
        SetStatus("Accessibility settings reset to defaults.");
    }

    private void StartCapture(string id, AccessibilityButton button) {
        _capturingId = id;
        // Key presses go to the focused control, so make sure it's this button.
        button.GrabFocus();
        RefreshKeyRows();
        SetStatus($"Press a key for \"{AltKeyBindings.Actions.First(a => a.Id == id).DisplayName}\". Esc cancels, Backspace clears.");
    }

    private void OnKeyButtonInput(string id, AccessibilityButton button, InputEvent e) {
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
            _capturingId = null;
            RefreshKeyRows();
            SetStatus("");
            return;
        }
        if (key == Key.Backspace || key == Key.Delete) {
            AltKeyBindings.SetAltKey(id, Key.None);
            _capturingId = null;
            RefreshKeyRows();
            SetStatus("");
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
}
