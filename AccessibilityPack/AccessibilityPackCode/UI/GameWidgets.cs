using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

namespace AccessibilityPack.AccessibilityPackCode.UI;

// Our own versions of the game's settings widgets, so our tab looks and behaves like
// the game's (including controller navigation).
//
// WHY SUBCLASSES
// The game's widgets come with their job built in (a copied volume slider would still
// change the volume). Their base classes are neutral, but each base class's _Ready
// refuses to run on anything except itself ("Don't call base._Ready()! Call
// ConnectSignals() instead."). So each subclass below overrides _Ready and calls the
// game's ConnectSignals(), which finds the widget's visual parts by child-node name.
// Those visual parts are copied from a real game widget by GameWidgetFactory.
//
// "partial" is required: Godot's code generator adds the glue that lets the engine
// call our _Ready and other overrides.

// Tick box (like "Fast Mode").
public partial class AccessibilityTickbox : NSettingsTickbox {
    public Action<bool>? Changed;
    private bool _startTicked;

    public void SetInitial(bool ticked) {
        _startTicked = ticked;
    }

    public override void _Ready() {
        ConnectSignals();
        IsTicked = _startTicked;
    }

    protected override void OnTick() {
        base.OnTick();
        Changed?.Invoke(true);
    }

    protected override void OnUntick() {
        base.OnUntick();
        Changed?.Invoke(false);
    }
}

// Left/right option picker (like "Screenshake").
public partial class AccessibilityPaginator : NPaginator {
    public Action<int>? Changed;
    private readonly List<string> _startOptions = new List<string>();
    private int _startIndex;

    public void SetInitial(IEnumerable<string> options, int index) {
        _startOptions.Clear();
        _startOptions.AddRange(options);
        _startIndex = index;
    }

    public override void _Ready() {
        ConnectSignals();
        _options.AddRange(_startOptions);
        ShowIndex(_startIndex);
    }

    // Shows an option without reporting it as a change (used when refreshing).
    public void ShowIndex(int index) {
        _currentIndex = Math.Clamp(index, 0, _options.Count - 1);
        _label.SetTextAutoSize(_options[_currentIndex]);
    }

    // The game calls this when the player pages left or right.
    protected override void OnIndexChanged(int index) {
        _currentIndex = index;
        _label.SetTextAutoSize(_options[index]);
        Changed?.Invoke(index);
    }
}

// Slider with a "value%" label (like "Master Volume").
//
// The game's slider assumes its range starts at 0 (a mouse click sets
// value = click position / width * max), so the inner slider runs from 0 to
// (max - min) and we add "min" back when reading it. Example for 80%-160%:
// the inner slider goes 0..80 and inner value 20 means 100%.
public partial class AccessibilitySlider : NSettingsSlider {
    public Action<int>? Changed;
    private int _minPercent = 0;
    private int _maxPercent = 100;
    private int _stepPercent = 5;
    private int _startPercent = 100;
    private bool _quiet;

    public void SetRange(int minPercent, int maxPercent, int stepPercent, int startPercent) {
        _minPercent = minPercent;
        _maxPercent = maxPercent;
        _stepPercent = stepPercent;
        _startPercent = startPercent;
    }

    public override void _Ready() {
        ConnectSignals();
        _slider.MinValue = 0;
        _slider.MaxValue = _maxPercent - _minPercent;
        _slider.Step = _stepPercent;
        // Connected after the game's own label update, so our text replaces it.
        _slider.Connect(Godot.Range.SignalName.ValueChanged, Callable.From<double>(OnInnerValueChanged));
        ShowPercent(_startPercent);
    }

    // Moves the handle without reporting it as a change (used when refreshing).
    public void ShowPercent(int percent) {
        _quiet = true;
        _slider.SetValueWithoutAnimation(percent - _minPercent);
        _quiet = false;
        UpdateLabel();
    }

    private void OnInnerValueChanged(double value) {
        UpdateLabel();
        if (!_quiet) {
            Changed?.Invoke(_minPercent + (int)Math.Round(value));
        }
    }

    private void UpdateLabel() {
        MegaLabel? label = GetNodeOrNull<MegaLabel>("SliderValue");
        label?.SetTextAutoSize($"{_minPercent + (int)Math.Round(_slider.Value)}%");
    }
}

// Big settings button (like "Reset").
public partial class AccessibilityButton : NSettingsButton {
    public Action? Clicked;

    public override void _Ready() {
        ConnectSignals();
    }

    public void SetText(string text) {
        MegaLabel? label = GetNodeOrNull<MegaLabel>("Label");
        if (label == null) {
            return;
        }
        if (IsInsideTree()) {
            label.SetTextAutoSize(text);
        } else {
            label.Text = text;
        }
    }

    protected override void OnRelease() {
        base.OnRelease();
        Clicked?.Invoke();
    }
}
