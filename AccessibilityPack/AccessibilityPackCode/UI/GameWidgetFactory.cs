using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

namespace AccessibilityPack.AccessibilityPackCode.UI;

// Finds real widgets on the game's own settings pages and copies their look into our
// widget classes (GameWidgets.cs).
//
// The game builds its widgets in scene files we can't read, so instead we:
// 1. find one of each kind on the game's pages (a tick box, a slider...),
// 2. duplicate it,
// 3. move the duplicate's children (images, labels, the focus frame...) into our own
//    widget, and copy its size and layout settings,
// 4. throw away the duplicate's now-empty root, which still had the game's behaviour.
public class GameWidgetFactory {
    // Groups + scripts + use instantiation: children keep their game scripts (the
    // inner slider, the focus frame...), but signal connections aren't copied.
    private const int DuplicateFlags = (int)(Node.DuplicateFlags.Groups | Node.DuplicateFlags.Scripts | Node.DuplicateFlags.UseInstantiation);

    // A row of the game's settings page. In the scene it's a MarginContainer, but some rows
    // have a game script whose C# class extends plain Control, so only Control is assumed.
    private readonly Control _row;
    private readonly MegaRichTextLabel _rowLabel;
    private readonly ColorRect _divider;
    private readonly NPaginator _paginator;
    private readonly NSettingsTickbox _tickbox;
    private readonly NSettingsSlider _slider;
    private readonly NSettingsButton _button;

    // Looks through the game's settings pages for one of each widget. Throws if any is
    // missing (e.g. after a game update), so the caller can fall back to plain controls.
    public GameWidgetFactory(IEnumerable<Node> gamePages) {
        List<Node> all = new List<Node>();
        foreach (Node page in gamePages) {
            CollectAll(page, all);
        }
        _paginator = Require<NPaginator>(all, n => true, "option picker");
        _tickbox = Require<NSettingsTickbox>(all, n => true, "tick box");
        _slider = Require<NSettingsSlider>(all, n => n.GetNodeOrNull("Slider") != null, "slider");
        _button = Require<NSettingsButton>(all, n => n.GetNodeOrNull("Label") != null && n.GetNodeOrNull("Image") != null, "button");
        _divider = Require<ColorRect>(all, n => n.Name.ToString().EndsWith("Divider") && n.GetParent() is VBoxContainer, "divider");
        _row = _tickbox.GetParent() as Control ?? throw new InvalidOperationException("row container not found");
        _rowLabel = _row.GetNodeOrNull<MegaRichTextLabel>("Label") ?? throw new InvalidOperationException("row label not found");
    }

    // ---------- widgets ----------

    public AccessibilityTickbox MakeTickbox() {
        return CopyLook(_tickbox, new AccessibilityTickbox());
    }

    public AccessibilityPaginator MakePaginator() {
        return CopyLook(_paginator, new AccessibilityPaginator());
    }

    public AccessibilitySlider MakeSlider() {
        return CopyLook(_slider, new AccessibilitySlider());
    }

    public AccessibilityButton MakeButton() {
        return CopyLook(_button, new AccessibilityButton());
    }

    // ---------- layout pieces ----------

    // One settings line: name on the left, widget on the right (like the game's rows).
    public MarginContainer MakeRow(string bbcodeText, Control? widget) {
        MarginContainer row = new MarginContainer();
        row.CustomMinimumSize = _row.CustomMinimumSize;
        row.SizeFlagsHorizontal = _row.SizeFlagsHorizontal;
        row.SizeFlagsVertical = _row.SizeFlagsVertical;
        foreach (string side in new string[] { "margin_left", "margin_top", "margin_right", "margin_bottom" }) {
            if (_row.HasThemeConstantOverride(side)) {
                row.AddThemeConstantOverride(side, _row.GetThemeConstant(side));
            }
        }
        row.AddChild(MakeRowLabel(bbcodeText));
        if (widget != null) {
            row.AddChild(widget);
        }
        return row;
    }

    // A row that only holds a heading, e.g. "[gold]Colors[/gold]".
    public MarginContainer MakeHeading(string text) {
        return MakeRow($"[gold]{text}[/gold]", null);
    }

    // Multi-line text in the game's font: wraps, and grows as tall as its text.
    public MegaRichTextLabel MakeText(string bbcodeText) {
        MegaRichTextLabel label = MakeRowLabel(bbcodeText);
        label.AutoSizeEnabled = false;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.FitContent = true;
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return label;
    }

    public ColorRect MakeDivider() {
        return (ColorRect)_divider.Duplicate(DuplicateFlags);
    }

    private MegaRichTextLabel MakeRowLabel(string bbcodeText) {
        MegaRichTextLabel label = (MegaRichTextLabel)_rowLabel.Duplicate(DuplicateFlags);
        label.Text = bbcodeText;
        return label;
    }

    // ---------- the copying ----------

    private static T CopyLook<T>(Control template, T target) where T : Control {
        Control copy = (Control)template.Duplicate(DuplicateFlags);

        // Size and layout settings of the widget's root node.
        target.CustomMinimumSize = copy.CustomMinimumSize;
        target.Size = copy.Size;
        target.SizeFlagsHorizontal = copy.SizeFlagsHorizontal;
        target.SizeFlagsVertical = copy.SizeFlagsVertical;
        target.FocusMode = copy.FocusMode;
        target.MouseFilter = copy.MouseFilter;
        target.LayoutDirection = copy.LayoutDirection;
        target.AnchorLeft = copy.AnchorLeft;
        target.AnchorTop = copy.AnchorTop;
        target.AnchorRight = copy.AnchorRight;
        target.AnchorBottom = copy.AnchorBottom;
        target.OffsetLeft = copy.OffsetLeft;
        target.OffsetTop = copy.OffsetTop;
        target.OffsetRight = copy.OffsetRight;
        target.OffsetBottom = copy.OffsetBottom;
        target.GrowHorizontal = copy.GrowHorizontal;
        target.GrowVertical = copy.GrowVertical;
        target.PivotOffset = copy.PivotOffset;
        target.Scale = copy.Scale;
        target.Theme = copy.Theme;
        target.Material = copy.Material;

        // Nodes owned by the copy's root. "Owner" is how Godot finds %UniqueName nodes,
        // which the game's ConnectSignals uses (e.g. "%TickboxVisuals"), so these must
        // be owned by our widget after the move.
        List<Node> owned = new List<Node>();
        CollectOwnedBy(copy, copy, owned);

        foreach (Node child in copy.GetChildren()) {
            copy.RemoveChild(child);
            target.AddChild(child);
        }
        foreach (Node node in owned) {
            node.Owner = target;
        }
        // Hover effects change shader settings, and Duplicate shares those settings
        // with the game's widget, so give every copied part its own.
        GiveOwnMaterials(target);
        // The empty duplicate root (with the game's behaviour) is no longer needed.
        copy.Free();
        return target;
    }

    private static void GiveOwnMaterials(Node node) {
        if (node is CanvasItem item && item.Material is ShaderMaterial shader) {
            item.Material = (ShaderMaterial)shader.Duplicate();
        }
        foreach (Node child in node.GetChildren()) {
            GiveOwnMaterials(child);
        }
    }

    private static void CollectOwnedBy(Node owner, Node node, List<Node> result) {
        foreach (Node child in node.GetChildren()) {
            if (child.Owner == owner) {
                result.Add(child);
            }
            CollectOwnedBy(owner, child, result);
        }
    }

    private static void CollectAll(Node node, List<Node> result) {
        result.Add(node);
        foreach (Node child in node.GetChildren()) {
            CollectAll(child, result);
        }
    }

    private static T Require<T>(List<Node> all, Func<T, bool> match, string what) where T : Node {
        foreach (Node node in all) {
            if (node is T typed && match(typed)) {
                return typed;
            }
        }
        throw new InvalidOperationException($"no game {what} found to copy");
    }
}
