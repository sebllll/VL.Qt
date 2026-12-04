using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using VL.Qt.Interop;
using VL.Qt.Wire;
using VL.Qt;

// Every property of the element table (elements.cpp) resolves to a QML property or a setter and takes a valid
// value. A typo in a qmlName only logs a warning at the first CREATE and then makes every SET of that property fail with -6.
// The types and properties come from Protocol.cs by reflection, so a new constant cannot be skipped silently: a Type
// without a row in s_typeProps or a Prop that is in no row and not exempt fails the test.
[TestFixture, NonParallelizable]
public static class ElementTableTest
{
    // Block 1..255 of Protocol.PropertyId: on every element type (commonProps() in elements.cpp).
    private const ushort commonMax = 255;

    // Type-specific properties per element type, mirrored from the tables in elements.cpp and the protocol.h comments.
    private static readonly Dictionary<ushort, ushort[]> s_typeProps = new()
    {
        [Protocol.ElementType.Group] = [Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.Rectangle] = [Protocol.PropertyId.Color, Protocol.PropertyId.Radius, Protocol.PropertyId.BorderColor, Protocol.PropertyId.BorderWidth],
        [Protocol.ElementType.Text] =
        [
            Protocol.PropertyId.Text, Protocol.PropertyId.FontFamily, Protocol.PropertyId.FontSize, Protocol.PropertyId.FontWeight, Protocol.PropertyId.FontItalic,
            Protocol.PropertyId.Color, Protocol.PropertyId.HorizontalAlignment, Protocol.PropertyId.VerticalAlignment, Protocol.PropertyId.WrapMode,
            Protocol.PropertyId.Elide, Protocol.PropertyId.LineHeight, Protocol.PropertyId.LetterSpacing, Protocol.PropertyId.FontSizeMode,
            Protocol.PropertyId.RenderType,
        ],
        [Protocol.ElementType.RichText] =
        [
            Protocol.PropertyId.Text, Protocol.PropertyId.TextFormat, Protocol.PropertyId.FontFamily, Protocol.PropertyId.FontSize,
            Protocol.PropertyId.FontWeight, Protocol.PropertyId.FontItalic, Protocol.PropertyId.Color, Protocol.PropertyId.HorizontalAlignment,
            Protocol.PropertyId.VerticalAlignment, Protocol.PropertyId.WrapMode, Protocol.PropertyId.Elide, Protocol.PropertyId.LineHeight,
            Protocol.PropertyId.LetterSpacing, Protocol.PropertyId.FontSizeMode, Protocol.PropertyId.RenderType,
        ],
        [Protocol.ElementType.Image] = [Protocol.PropertyId.Image, Protocol.PropertyId.FillMode, Protocol.PropertyId.Smooth],
        [Protocol.ElementType.Row] = [Protocol.PropertyId.Spacing, Protocol.PropertyId.Padding, Protocol.PropertyId.ChildAlignment, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.Column] = [Protocol.PropertyId.Spacing, Protocol.PropertyId.Padding, Protocol.PropertyId.ChildAlignment, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.Grid] =
        [
            Protocol.PropertyId.Columns, Protocol.PropertyId.Rows, Protocol.PropertyId.FlowDirection, Protocol.PropertyId.Spacing, Protocol.PropertyId.Padding,
            Protocol.PropertyId.HorizontalAlignment, Protocol.PropertyId.VerticalAlignment, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.Flow] =
        [
            Protocol.PropertyId.FlowDirection, Protocol.PropertyId.Spacing, Protocol.PropertyId.Padding,
            Protocol.PropertyId.HorizontalAlignment, Protocol.PropertyId.VerticalAlignment, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.Video] =
        [
            Protocol.PropertyId.Source, Protocol.PropertyId.FillMode, Protocol.PropertyId.Playing, Protocol.PropertyId.Loop, Protocol.PropertyId.KeepLastFrame,
            Protocol.PropertyId.PlaybackRate, Protocol.PropertyId.Volume, Protocol.PropertyId.AudioTap,
        ],
        [Protocol.ElementType.Button] = [Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoRepeat, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.RoundButton] = [Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoRepeat, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.ToolButton] = [Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoRepeat, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.RadioButton] = [Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.Value, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.DelayButton] = [Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.Delay, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.SpinBox] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Minimum, Protocol.PropertyId.Maximum, Protocol.PropertyId.Step, Protocol.PropertyId.Editable,
            Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.CheckBox] = [Protocol.PropertyId.Value, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.Switch] = [Protocol.PropertyId.Value, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.Slider] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Minimum, Protocol.PropertyId.Maximum, Protocol.PropertyId.Step, Protocol.PropertyId.Orientation,
            Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.TextField] =
            [Protocol.PropertyId.Value, Protocol.PropertyId.Placeholder, Protocol.PropertyId.Editable, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.TextArea] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Placeholder, Protocol.PropertyId.Editable, Protocol.PropertyId.Wrap,
            Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.ComboBox] = [Protocol.PropertyId.Items, Protocol.PropertyId.Value, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.Dial] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Minimum, Protocol.PropertyId.Maximum, Protocol.PropertyId.Step, Protocol.PropertyId.Wrap,
            Protocol.PropertyId.InputMode, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.RangeSlider] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Minimum, Protocol.PropertyId.Maximum, Protocol.PropertyId.Step, Protocol.PropertyId.Orientation,
            Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.Tumbler] =
        [
            Protocol.PropertyId.Items, Protocol.PropertyId.Value, Protocol.PropertyId.VisibleItemCount, Protocol.PropertyId.Wrap,
            Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.ProgressBar] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Minimum, Protocol.PropertyId.Maximum, Protocol.PropertyId.Indeterminate,
            Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.BusyIndicator] = [Protocol.PropertyId.Running, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.PageIndicator] =
            [Protocol.PropertyId.Count, Protocol.PropertyId.Value, Protocol.PropertyId.Interactive, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.TabBar] = [Protocol.PropertyId.Value, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.TabButton] = [Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.SwipeView] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Interactive, Protocol.PropertyId.Orientation, Protocol.PropertyId.Enabled,
            Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.StackView] = [Protocol.PropertyId.Value, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.Drawer] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Edge, Protocol.PropertyId.Modal, Protocol.PropertyId.Interactive,
            Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.Popup] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Modal, Protocol.PropertyId.ClosePolicy, Protocol.PropertyId.Enabled,
            Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.Dialog] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Title, Protocol.PropertyId.StandardButtons, Protocol.PropertyId.Modal,
            Protocol.PropertyId.ClosePolicy, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.Frame] = [Protocol.PropertyId.Padding, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.Pane] = [Protocol.PropertyId.Padding, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.GroupBox] = [Protocol.PropertyId.Title, Protocol.PropertyId.Padding, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.Page] =
        [
            Protocol.PropertyId.Title, Protocol.PropertyId.Header, Protocol.PropertyId.Footer, Protocol.PropertyId.Padding,
            Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.ScrollView] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.HorizontalScrollBar, Protocol.PropertyId.VerticalScrollBar,
            Protocol.PropertyId.ScrollBarKind, Protocol.PropertyId.Padding, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.SplitView] =
            [Protocol.PropertyId.Orientation, Protocol.PropertyId.Sizes, Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.Menu] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Title, Protocol.PropertyId.ClosePolicy, Protocol.PropertyId.Enabled,
            Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.MenuItem] =
        [
            Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.Checkable, Protocol.PropertyId.Value,
            Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.MenuBar] = [Protocol.PropertyId.Enabled, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.MenuSeparator] = [Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.ToolSeparator] = [Protocol.PropertyId.Orientation, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.FileDialog] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Title, Protocol.PropertyId.FileMode, Protocol.PropertyId.NameFilters,
            Protocol.PropertyId.CurrentFolder, Protocol.PropertyId.SelectedFile,
        ],
        [Protocol.ElementType.FolderDialog] = [Protocol.PropertyId.Value, Protocol.PropertyId.Title, Protocol.PropertyId.CurrentFolder],
        [Protocol.ElementType.ColorDialog] =
            [Protocol.PropertyId.Value, Protocol.PropertyId.Title, Protocol.PropertyId.Color, Protocol.PropertyId.ShowAlpha],
        [Protocol.ElementType.FontDialog] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Title, Protocol.PropertyId.FontFamily, Protocol.PropertyId.FontSize,
            Protocol.PropertyId.FontWeight, Protocol.PropertyId.FontItalic,
        ],
        [Protocol.ElementType.MessageDialog] =
        [
            Protocol.PropertyId.Value, Protocol.PropertyId.Title, Protocol.PropertyId.Text, Protocol.PropertyId.InformativeText,
            Protocol.PropertyId.DetailedText, Protocol.PropertyId.StandardButtons,
        ],
        [Protocol.ElementType.ListView] = [Protocol.PropertyId.SlotRows, Protocol.PropertyId.RowHeight, Protocol.PropertyId.Value,
            Protocol.PropertyId.SelectionMode, Protocol.PropertyId.Selection],
        [Protocol.ElementType.GridView] = [Protocol.PropertyId.SlotRows, Protocol.PropertyId.CellSize, Protocol.PropertyId.Flow, Protocol.PropertyId.Value,
            Protocol.PropertyId.SelectionMode, Protocol.PropertyId.Selection],
        [Protocol.ElementType.TreeView] = [Protocol.PropertyId.SlotRows, Protocol.PropertyId.RowHeight, Protocol.PropertyId.Value,
            Protocol.PropertyId.SelectionMode, Protocol.PropertyId.Selection, Protocol.PropertyId.Indentation, Protocol.PropertyId.Expanded],
        [Protocol.ElementType.TableView] = [Protocol.PropertyId.SlotRows, Protocol.PropertyId.SlotColumns, Protocol.PropertyId.ViewLink,
            Protocol.PropertyId.ColumnCount, Protocol.PropertyId.ColumnWidths, Protocol.PropertyId.RowHeight, Protocol.PropertyId.Value,
            Protocol.PropertyId.CurrentColumn, Protocol.PropertyId.SelectionMode, Protocol.PropertyId.Selection],
        [Protocol.ElementType.HorizontalHeaderView] = [Protocol.PropertyId.ViewLink, Protocol.PropertyId.ColumnCount, Protocol.PropertyId.HeaderTitles],
        [Protocol.ElementType.VerticalHeaderView] = [Protocol.PropertyId.ViewLink, Protocol.PropertyId.ColumnCount, Protocol.PropertyId.HeaderTitles],
        [Protocol.ElementType.ItemDelegate] =
            [Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.Image, Protocol.PropertyId.Highlighted, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.CheckDelegate] =
            [Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.Image, Protocol.PropertyId.Highlighted, Protocol.PropertyId.Value, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.RadioDelegate] =
            [Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.Image, Protocol.PropertyId.Highlighted, Protocol.PropertyId.Value, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.SwitchDelegate] =
            [Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.Image, Protocol.PropertyId.Highlighted, Protocol.PropertyId.Value, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.SwipeDelegate] =
        [
            Protocol.PropertyId.Text, Protocol.PropertyId.Enabled, Protocol.PropertyId.Image, Protocol.PropertyId.Highlighted, Protocol.PropertyId.AutoSize,
            Protocol.PropertyId.LeftAction, Protocol.PropertyId.RightAction, Protocol.PropertyId.SwipeBehavior, Protocol.PropertyId.Close,
        ],
        [Protocol.ElementType.Shader] =
        [
            Protocol.PropertyId.FragmentShader, Protocol.PropertyId.VertexShader, Protocol.PropertyId.Blending, Protocol.PropertyId.MeshResolution,
            Protocol.PropertyId.Source, Protocol.PropertyId.AutoSize,
        ],
        [Protocol.ElementType.Qml] = [Protocol.PropertyId.QmlSource, Protocol.PropertyId.QmlReload, Protocol.PropertyId.AutoSize],
        [Protocol.ElementType.Shape] =
        [
            Protocol.PropertyId.ShapePoints, Protocol.PropertyId.ShapeClosed, Protocol.PropertyId.ShapePath, Protocol.PropertyId.ShapeFill,
            Protocol.PropertyId.ShapeStrokeColor, Protocol.PropertyId.ShapeStrokeWidth, Protocol.PropertyId.ShapeCap, Protocol.PropertyId.ShapeJoin,
            Protocol.PropertyId.ShapeMiterLimit, Protocol.PropertyId.ShapeDash, Protocol.PropertyId.ShapeDashOffset, Protocol.PropertyId.ShapeTrimStart,
            Protocol.PropertyId.ShapeTrimEnd, Protocol.PropertyId.ShapeTrimOffset, Protocol.PropertyId.ShapeFillRule,
        ],
    };

    // Default value type of each property (protocol.h comments); TypeValueType has the per-type exceptions.
    private static readonly Dictionary<ushort, ushort> s_valueType = new()
    {
        [Protocol.PropertyId.Size] = Protocol.ValueType.Vec2,
        [Protocol.PropertyId.Transform] = Protocol.ValueType.Mat4,
        [Protocol.PropertyId.Opacity] = Protocol.ValueType.F32,
        [Protocol.PropertyId.Visible] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.Clip] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.Anchor] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Debug] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.Color] = Protocol.ValueType.Color,
        [Protocol.PropertyId.Radius] = Protocol.ValueType.F32,
        [Protocol.PropertyId.BorderColor] = Protocol.ValueType.Color,
        [Protocol.PropertyId.BorderWidth] = Protocol.ValueType.F32,
        [Protocol.PropertyId.Text] = Protocol.ValueType.String,
        [Protocol.PropertyId.FontFamily] = Protocol.ValueType.String,
        [Protocol.PropertyId.FontSize] = Protocol.ValueType.F32,
        [Protocol.PropertyId.FontWeight] = Protocol.ValueType.I32,
        [Protocol.PropertyId.FontItalic] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.HorizontalAlignment] = Protocol.ValueType.I32,
        [Protocol.PropertyId.VerticalAlignment] = Protocol.ValueType.I32,
        [Protocol.PropertyId.WrapMode] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Elide] = Protocol.ValueType.I32,
        [Protocol.PropertyId.LineHeight] = Protocol.ValueType.F32,
        [Protocol.PropertyId.LetterSpacing] = Protocol.ValueType.F32,
        [Protocol.PropertyId.FontSizeMode] = Protocol.ValueType.I32,
        [Protocol.PropertyId.RenderType] = Protocol.ValueType.I32,
        [Protocol.PropertyId.TextFormat] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Source] = Protocol.ValueType.String, // Shader: Ref
        [Protocol.PropertyId.FillMode] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Smooth] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.Image] = Protocol.ValueType.U64,
        [Protocol.PropertyId.Spacing] = Protocol.ValueType.F32,
        [Protocol.PropertyId.Padding] = Protocol.ValueType.F32,
        [Protocol.PropertyId.ChildAlignment] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Columns] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Rows] = Protocol.ValueType.I32,
        [Protocol.PropertyId.FlowDirection] = Protocol.ValueType.I32,
        [Protocol.PropertyId.AutoSize] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.Playing] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.Loop] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.PlaybackRate] = Protocol.ValueType.F32,
        [Protocol.PropertyId.Volume] = Protocol.ValueType.F32,
        [Protocol.PropertyId.KeepLastFrame] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.AudioTap] = Protocol.ValueType.U64,
        [Protocol.PropertyId.Enabled] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.AutoRepeat] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.Delay] = Protocol.ValueType.F32,
        // SpinBox, ComboBox, Tumbler, PageIndicator, TabBar, SwipeView, StackView I32 (the default here);
        // CheckBox/Switch/RadioButton/Drawer/Popup/Dialog/Menu/MenuItem/system dialogs Bool, Slider/Dial/ProgressBar F32,
        // RangeSlider/ScrollView Vec2, TextField/TextArea String
        [Protocol.PropertyId.Value] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Minimum] = Protocol.ValueType.I32, // SpinBox; Slider F32
        [Protocol.PropertyId.Maximum] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Step] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Editable] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.Orientation] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Placeholder] = Protocol.ValueType.String,
        [Protocol.PropertyId.Wrap] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.InputMode] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Items] = Protocol.ValueType.List,
        [Protocol.PropertyId.VisibleItemCount] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Indeterminate] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.Running] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.Count] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Interactive] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.Edge] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Modal] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.ClosePolicy] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Title] = Protocol.ValueType.String,
        [Protocol.PropertyId.StandardButtons] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Header] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Footer] = Protocol.ValueType.I32,
        [Protocol.PropertyId.HorizontalScrollBar] = Protocol.ValueType.I32,
        [Protocol.PropertyId.VerticalScrollBar] = Protocol.ValueType.I32,
        [Protocol.PropertyId.ScrollBarKind] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Sizes] = Protocol.ValueType.F32Array,
        [Protocol.PropertyId.Checkable] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.FileMode] = Protocol.ValueType.I32,
        [Protocol.PropertyId.NameFilters] = Protocol.ValueType.List,
        [Protocol.PropertyId.CurrentFolder] = Protocol.ValueType.String,
        [Protocol.PropertyId.SelectedFile] = Protocol.ValueType.String,
        [Protocol.PropertyId.ShowAlpha] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.InformativeText] = Protocol.ValueType.String,
        [Protocol.PropertyId.DetailedText] = Protocol.ValueType.String,
        [Protocol.PropertyId.FragmentShader] = Protocol.ValueType.U64,
        [Protocol.PropertyId.VertexShader] = Protocol.ValueType.U64,
        [Protocol.PropertyId.Blending] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.MeshResolution] = Protocol.ValueType.Ivec2,
        [Protocol.PropertyId.QmlSource] = Protocol.ValueType.String,
        [Protocol.PropertyId.QmlReload] = Protocol.ValueType.I32,
        [Protocol.PropertyId.ShapePoints] = Protocol.ValueType.F32Array,
        [Protocol.PropertyId.ShapeClosed] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.ShapePath] = Protocol.ValueType.Path,
        [Protocol.PropertyId.ShapeFill] = Protocol.ValueType.Color,
        [Protocol.PropertyId.ShapeStrokeColor] = Protocol.ValueType.Color,
        [Protocol.PropertyId.ShapeStrokeWidth] = Protocol.ValueType.F32,
        [Protocol.PropertyId.ShapeCap] = Protocol.ValueType.I32,
        [Protocol.PropertyId.ShapeJoin] = Protocol.ValueType.I32,
        [Protocol.PropertyId.ShapeMiterLimit] = Protocol.ValueType.F32,
        [Protocol.PropertyId.ShapeDash] = Protocol.ValueType.F32Array,
        [Protocol.PropertyId.ShapeDashOffset] = Protocol.ValueType.F32,
        [Protocol.PropertyId.ShapeTrimStart] = Protocol.ValueType.F32,
        [Protocol.PropertyId.ShapeTrimEnd] = Protocol.ValueType.F32,
        [Protocol.PropertyId.ShapeTrimOffset] = Protocol.ValueType.F32,
        [Protocol.PropertyId.ShapeFillRule] = Protocol.ValueType.I32,
        [Protocol.PropertyId.SlotRows] = Protocol.ValueType.List,
        [Protocol.PropertyId.RowHeight] = Protocol.ValueType.F32,
        [Protocol.PropertyId.SelectionMode] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Selection] = Protocol.ValueType.List,
        [Protocol.PropertyId.CellSize] = Protocol.ValueType.Vec2,
        [Protocol.PropertyId.Flow] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Expanded] = Protocol.ValueType.List,
        [Protocol.PropertyId.Indentation] = Protocol.ValueType.F32,
        [Protocol.PropertyId.ViewLink] = Protocol.ValueType.I32,
        [Protocol.PropertyId.ColumnCount] = Protocol.ValueType.I32,
        [Protocol.PropertyId.ColumnWidths] = Protocol.ValueType.F32Array,
        [Protocol.PropertyId.HeaderTitles] = Protocol.ValueType.List,
        [Protocol.PropertyId.CurrentColumn] = Protocol.ValueType.I32,
        [Protocol.PropertyId.SlotColumns] = Protocol.ValueType.List,
        [Protocol.PropertyId.Highlighted] = Protocol.ValueType.Bool,
        [Protocol.PropertyId.LeftAction] = Protocol.ValueType.String,
        [Protocol.PropertyId.RightAction] = Protocol.ValueType.String,
        [Protocol.PropertyId.SwipeBehavior] = Protocol.ValueType.I32,
        [Protocol.PropertyId.Close] = Protocol.ValueType.I32,
    };

    // Not element table properties: input handler properties (only on handler objects) and the keys of the effect chain
    // (SET of them is UnknownProperty, protocol.h "Effect chain").
    private static bool IsExempt(ushort prop) =>
        prop >= Protocol.PropertyId.AcceptedButtons && prop <= Protocol.PropertyId.Timeout
        || prop >= Protocol.MultiEffectKey.BlurEnabled && prop <= Protocol.MultiEffectKey.MaskInverted;

    private static ushort TypeValueType(ushort type, ushort prop)
    {
        if (type == Protocol.ElementType.Shader && prop == Protocol.PropertyId.Source)
            return Protocol.ValueType.Ref;
        if (type == Protocol.ElementType.Grid && prop == Protocol.PropertyId.Spacing)
            return Protocol.ValueType.Vec2; // column gap, row gap
        if ((type == Protocol.ElementType.CheckBox || type == Protocol.ElementType.Switch || type == Protocol.ElementType.RadioButton
                || type == Protocol.ElementType.Drawer || type == Protocol.ElementType.Popup || type == Protocol.ElementType.Dialog
                || type == Protocol.ElementType.Menu || type == Protocol.ElementType.MenuItem
                || type is >= Protocol.ElementType.CheckDelegate and <= Protocol.ElementType.SwitchDelegate
                || type is >= Protocol.ElementType.FileDialog and <= Protocol.ElementType.MessageDialog)
            && prop == Protocol.PropertyId.Value)
            return Protocol.ValueType.Bool;
        if ((type == Protocol.ElementType.TextField || type == Protocol.ElementType.TextArea) && prop == Protocol.PropertyId.Value)
            return Protocol.ValueType.String;
        if ((type == Protocol.ElementType.RangeSlider || type == Protocol.ElementType.ScrollView) && prop == Protocol.PropertyId.Value)
            return Protocol.ValueType.Vec2;
        if ((type == Protocol.ElementType.Slider || type == Protocol.ElementType.Dial || type == Protocol.ElementType.RangeSlider
                || type == Protocol.ElementType.ProgressBar)
            && (prop == Protocol.PropertyId.Value || prop == Protocol.PropertyId.Minimum || prop == Protocol.PropertyId.Maximum || prop == Protocol.PropertyId.Step))
            return Protocol.ValueType.F32;
        return s_valueType[prop];
    }

    private static List<(string Name, ushort Value)> Constants(Type holder) =>
        holder.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(ushort))
            .Select(f => (f.Name, (ushort)f.GetRawConstantValue()!))
            .ToList();

    /// <summary>Element table: every property of every element type resolves and takes a valid value.</summary>
    [Test, Category("element-table")]
    public static void ElementTable() => Scenario.Run(Run);

    /// <summary>Navigation, popup and layout-container hosts with children: attach, move, detach, destroy of a child and of the host, RESET, no Qt warning;
    /// the ToolTip handler with its properties.</summary>
    [Test, Category("navigation-children")]
    public static void NavigationChildren() => Scenario.Run(RunNavigationChildren);

    private static void Run(Scenario s)
    {
        var typeNames = Constants(typeof(Protocol.ElementType)).ToDictionary(c => c.Value, c => c.Name);
        var propNames = Constants(typeof(Protocol.PropertyId)).ToDictionary(c => c.Value, c => c.Name);

        // Completeness: a new element type or property must get a row here.
        foreach (var (name, typeId) in Constants(typeof(Protocol.ElementType)).Where(c => (c.Value < Protocol.ElementType.HoverHandler || c.Value > Protocol.ElementType.KeyHandler) && c.Value != Protocol.ElementType.ToolTipHandler))
            s.Check(s_typeProps.ContainsKey(typeId), $"element-table: type {name} ({typeId}) has a row in s_typeProps");
        var covered = s_typeProps.Values.SelectMany(p => p).ToHashSet();
        foreach (var (name, propId) in Constants(typeof(Protocol.PropertyId)))
        {
            if (propId <= commonMax)
                s.Check(s_valueType.ContainsKey(propId), $"element-table: common property {name} ({propId}) has a value type");
            else if (!IsExempt(propId))
                s.Check(covered.Contains(propId) && s_valueType.ContainsKey(propId),
                    $"element-table: property {name} ({propId}) is in a type row and has a value type");
        }

        var w = NativeCalls.CreateWindow(400, 300, "VL.Qt element table test");
        s.Check(w != SceneHandle.Null, "element-table: window_create");
        if (w == SceneHandle.Null)
            return;
        try
        {
            Native.vlqt_window_show(w);
            var buf = new Buf();
            const uint id = 1, helper = 2;
            foreach (var (type, extra) in s_typeProps.OrderBy(t => t.Key))
            {
                var typeName = typeNames.TryGetValue(type, out var tn) ? tn : type.ToString();
                var logStart = QtHost.LogLength;
                // The helper is the Input of a Shader (REF value).
                var rc = Native.Apply(w, buf.Clear().Create(helper, Protocol.ElementType.Rectangle).Reparent(helper, 0, 0)
                    .Create(id, type).Reparent(id, 0, 1).Span);
                s.Check(rc == 0, $"element-table: {typeName} create ({rc}) {(rc != 0 ? Native.LastError() : "")}");
                if (rc != 0)
                    continue;
                foreach (var prop in propNames.Keys.Where(p => p <= commonMax).Concat(extra))
                {
                    var vt = TypeValueType(type, prop);
                    rc = Native.Apply(w, buf.Clear().Set(id, prop, vt, ValueFor(type, prop, vt)).Span);
                    s.Check(rc == 0, $"element-table: {typeName}.{propNames[prop]} (id {prop}, value type {vt}) SET ({rc}) {(rc != 0 ? Native.LastError() : "")}");
                }
                s.Pump(2);
                var bad = QtHost.LogSince(logStart).Split('\n').Where(l => l.Contains("vlqt.elements")).ToList();
                s.Check(bad.Count == 0, $"element-table: {typeName} no vlqt.elements warning ({string.Join(" | ", bad)})");
                Native.Apply(w, buf.Clear().Destroy(id).Destroy(helper).Span);
            }
        }
        finally
        {
            Native.vlqt_scene_destroy(w);
        }
    }

    // The hosts TabBar, SwipeView, StackView, Drawer, Popup, Dialog and the layout containers take their children through
    // TypeDef::attachChild / detachChild: every structural command a Reconciler sends (REPARENT with an index, a move within the
    // host, REPARENT elsewhere, DESTROY of a child or of the host, RESET) has to apply, and Qt must not complain (a QML error or a
    // warning of the elements).
    private static void RunNavigationChildren(Scenario s)
    {
        var w = NativeCalls.CreateWindow(400, 300, "VL.Qt navigation children test");
        s.Check(w != SceneHandle.Null, "navigation-children: window_create");
        if (w == SceneHandle.Null)
            return;
        try
        {
            Native.vlqt_window_show(w);
            var buf = new Buf();
            const uint host = 1, group = 9;
            foreach (var (hostType, childType) in new (ushort, ushort)[]
            {
                (Protocol.ElementType.TabBar, Protocol.ElementType.TabButton),
                (Protocol.ElementType.SwipeView, Protocol.ElementType.Rectangle),
                (Protocol.ElementType.StackView, Protocol.ElementType.Rectangle),
                (Protocol.ElementType.Drawer, Protocol.ElementType.Rectangle),
                (Protocol.ElementType.Popup, Protocol.ElementType.Rectangle),
                (Protocol.ElementType.Dialog, Protocol.ElementType.Rectangle),
                (Protocol.ElementType.Frame, Protocol.ElementType.Rectangle),
                (Protocol.ElementType.Pane, Protocol.ElementType.Rectangle),
                (Protocol.ElementType.GroupBox, Protocol.ElementType.Rectangle),
                (Protocol.ElementType.Page, Protocol.ElementType.Rectangle),
                (Protocol.ElementType.ScrollView, Protocol.ElementType.Rectangle),
                (Protocol.ElementType.SplitView, Protocol.ElementType.Rectangle),
            })
            {
                var name = hostType.ToString();
                var logStart = QtHost.LogLength;
                void Apply(string what)
                {
                    var rc = Native.Apply(w, buf.Span);
                    s.Check(rc == 0, $"navigation-children: {name} {what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
                    buf.Clear();
                    s.Pump(3);
                }
                // The property that follows the children of the host: the index or open state, the Page's header and footer, the scroll
                // offset, the pane sizes, or (Frame, Pane, GroupBox: nothing of the kind) the padding.
                void SetValue(uint id, int index, bool open)
                {
                    switch (hostType)
                    {
                        case Protocol.ElementType.Drawer or Protocol.ElementType.Popup or Protocol.ElementType.Dialog:
                            buf.Set(id, Protocol.PropertyId.Value, Protocol.ValueType.Bool, new[] { open ? (byte)1 : (byte)0 });
                            break;
                        case Protocol.ElementType.Page:
                            buf.Set(id, Protocol.PropertyId.Header, Protocol.ValueType.I32, BitConverter.GetBytes(index))
                                .Set(id, Protocol.PropertyId.Footer, Protocol.ValueType.I32, BitConverter.GetBytes(open ? index : index + 1));
                            break;
                        case Protocol.ElementType.ScrollView:
                            buf.Set(id, Protocol.PropertyId.Value, Protocol.ValueType.Vec2,
                                BitConverter.GetBytes(10f * index).Concat(BitConverter.GetBytes(5f * index)).ToArray());
                            break;
                        case Protocol.ElementType.SplitView:
                            buf.Set(id, Protocol.PropertyId.Sizes, Protocol.ValueType.F32Array,
                                BitConverter.GetBytes(3u).Concat(new[] { 30f + index, 0f, 20f }.SelectMany(BitConverter.GetBytes)).ToArray());
                            break;
                        case Protocol.ElementType.Frame or Protocol.ElementType.Pane or Protocol.ElementType.GroupBox:
                            buf.Set(id, Protocol.PropertyId.Padding, Protocol.ValueType.F32, BitConverter.GetBytes(open ? 4f * index : -1f));
                            break;
                        default:
                            buf.Set(id, Protocol.PropertyId.Value, Protocol.ValueType.I32, BitConverter.GetBytes(index));
                            break;
                    }
                }

                // Host with three children, VALUE set after them (the order of the Reconciler), another VALUE, a new child in front.
                buf.Create(host, hostType).Reparent(host, 0, 0).Create(group, Protocol.ElementType.Group).Reparent(group, 0, 1);
                for (uint i = 0; i < 3; i++)
                    buf.Create(10 + i, childType).Reparent(10 + i, host, i);
                SetValue(host, 1, true);
                Apply("create with three children");
                SetValue(host, 2, false);
                Apply("VALUE 2");
                buf.Create(20, childType).Reparent(20, host, 0);
                SetValue(host, 2, true);
                Apply("child in front");
                // Move within the host (also to the end and past it), out to a Group and back, the index beyond the end.
                buf.Reparent(20, host, 3).Reparent(11, host, 0).Reparent(12, host, 99);
                Apply("moves within the host");
                buf.Reparent(10, group, 0);
                Apply("child to a Group");
                buf.Reparent(10, host, 1);
                Apply("child back");
                // Destroy a child that is on the stack / current / not, then the host with the rest.
                buf.Destroy(11).Destroy(20);
                SetValue(host, 0, false);
                Apply("destroy children");
                buf.Destroy(host);
                Apply("destroy the host with its children");
                s.Check(true, "navigation-children: " + name + " ok");

                // The same again, ended by RESET.
                buf.Create(host, hostType).Reparent(host, 0, 0);
                for (uint i = 0; i < 2; i++)
                    buf.Create(30 + i, childType).Reparent(30 + i, host, i);
                SetValue(host, 1, true);
                Apply("create again");
                buf.Reset();
                Apply("RESET");
                var bad = QtHost.LogSince(logStart).Split('\n').Where(l => l.Contains("vlqt.elements") || l.Contains("qml:") || l.Contains("TypeError")).ToList();
                s.Check(bad.Count == 0, $"navigation-children: {name} no QML or elements warning ({string.Join(" | ", bad)})");
            }

            // The ToolTip handler at an element and at a popup: properties before and after the REPARENT (also a SET VALUE that opens it
            // at once), a bad value, DESTROY of the handler, of its owner.
            {
                var logStart = QtHost.LogLength;
                const uint owner = 40, tip = 41, popup = 42, popupTip = 43;
                byte[] Str(string text) => BitConverter.GetBytes(Encoding.UTF8.GetByteCount(text)).Concat(Encoding.UTF8.GetBytes(text)).ToArray();
                void Apply(string what, Native.Result expected = 0)
                {
                    var rc = Native.Apply(w, buf.Span);
                    s.Check(rc == expected, $"navigation-children: ToolTip {what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
                    buf.Clear();
                    s.Pump(3);
                }
                buf.Create(owner, Protocol.ElementType.Button).Reparent(owner, 0, 0)
                    .Create(tip, Protocol.ElementType.ToolTipHandler)
                    .Set(tip, Protocol.PropertyId.Text, Protocol.ValueType.String, Str("Tip"))
                    .Set(tip, Protocol.PropertyId.Delay, Protocol.ValueType.F32, BitConverter.GetBytes(0.1f))
                    .Reparent(tip, owner, 0)
                    .Set(tip, Protocol.PropertyId.Timeout, Protocol.ValueType.F32, BitConverter.GetBytes(0.5f))
                    .Set(tip, Protocol.PropertyId.Value, Protocol.ValueType.Bool, new byte[] { 1 });
                Apply("create, SET before and after the REPARENT, VALUE true");
                buf.Set(tip, Protocol.PropertyId.Text, Protocol.ValueType.String, Str(""))
                    .Set(tip, Protocol.PropertyId.Value, Protocol.ValueType.Bool, new byte[] { 0 });
                Apply("empty text, VALUE false");
                buf.Set(tip, Protocol.PropertyId.Delay, Protocol.ValueType.F32, BitConverter.GetBytes(-1f));
                Apply("negative delay is a bad value", Native.Result.BadArgument);
                buf.Create(popup, Protocol.ElementType.Popup).Reparent(popup, 0, 1)
                    .Create(popupTip, Protocol.ElementType.ToolTipHandler).Reparent(popupTip, popup, 0)
                    .Set(popupTip, Protocol.PropertyId.Text, Protocol.ValueType.String, Str("In a popup"))
                    .Set(popup, Protocol.PropertyId.Value, Protocol.ValueType.Bool, new byte[] { 1 });
                Apply("handler at a popup");
                buf.Destroy(tip).Destroy(owner).Destroy(popup);
                Apply("destroy the handler, the owner and the popup");
                var bad = QtHost.LogSince(logStart).Split('\n').Where(l => l.Contains("vlqt.elements") || l.Contains("vlqt.events") || l.Contains("qml:") || l.Contains("TypeError")).ToList();
                s.Check(bad.Count == 0, $"navigation-children: ToolTip no QML or events warning ({string.Join(" | ", bad)})");
            }
        }
        finally
        {
            Native.vlqt_scene_destroy(w);
        }
    }
    // A valid value of the property's value type; properties with a narrower range than their type get their own.
    private static byte[] ValueFor(ushort type, ushort prop, ushort vt)
    {
        var b = new List<byte>();
        void F(params float[] f) { foreach (var x in f) b.AddRange(BitConverter.GetBytes(x)); }
        void I(params int[] i) { foreach (var x in i) b.AddRange(BitConverter.GetBytes(x)); }
        switch (vt)
        {
            case Protocol.ValueType.F32: F(prop == Protocol.PropertyId.FontSize ? 12f : 1f); break;
            case Protocol.ValueType.I32:
                switch (prop)
                {
                    case Protocol.PropertyId.Anchor: I(GeometryExtensions.AlignTopLeft); break;
                    case Protocol.PropertyId.FontWeight: I(400); break;
                    case Protocol.PropertyId.HorizontalAlignment: I(0x1); break; // AlignLeft
                    case Protocol.PropertyId.VerticalAlignment: I(0x20); break; // AlignTop
                    case Protocol.PropertyId.ChildAlignment: I(type == Protocol.ElementType.Row ? 0x20 : 0x1); break;
                    case Protocol.PropertyId.Orientation: I(1); break;
                    case Protocol.PropertyId.VisibleItemCount: I(5); break;
                    case Protocol.PropertyId.Count: I(3); break;
                    case Protocol.PropertyId.Edge: I(2); break; // Qt::LeftEdge
                    case Protocol.PropertyId.StandardButtons: I(0x400); break; // Ok: the MessageDialog takes no empty set
                    case Protocol.PropertyId.Maximum: I(10); break;
                    case Protocol.PropertyId.Value: case Protocol.PropertyId.Step: I(1); break;
                    default: I(0); break; // enums: first value
                }
                break;
            case Protocol.ValueType.Bool: b.Add(prop == Protocol.PropertyId.Debug ? (byte)0 : (byte)1); break;
            case Protocol.ValueType.Color: F(1, 0, 0, 1); break;
            case Protocol.ValueType.Mat4: F(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1); break;
            case Protocol.ValueType.Vec2: F(100, 50); break;
            case Protocol.ValueType.Ivec2: I(1, 1); break;
            case Protocol.ValueType.U64: b.AddRange(new byte[8]); break; // 0 = none
            case Protocol.ValueType.Ref: I(2); break;
            case Protocol.ValueType.String:
                var text = prop == Protocol.PropertyId.Source || prop == Protocol.PropertyId.QmlSource ? ""
                    : prop == Protocol.PropertyId.FontFamily ? "Arial" : "x";
                var utf8 = Encoding.UTF8.GetBytes(text);
                I(utf8.Length);
                b.AddRange(utf8);
                break;
            case Protocol.ValueType.F32Array when prop == Protocol.PropertyId.ColumnWidths: I(2); F(10, 20); break; // widths must be > 0
            case Protocol.ValueType.F32Array: I(4); F(0, 0, 10, 10); break;
            // LIST of I32: slot 0 built for row 0 (SLOT_ROWS) and column 0 (SLOT_COLUMNS), row 0 selected (SELECTION) or expanded (EXPANDED)
            case Protocol.ValueType.List when prop == Protocol.PropertyId.SlotRows || prop == Protocol.PropertyId.SlotColumns
                || prop == Protocol.PropertyId.Selection || prop == Protocol.PropertyId.Expanded:
                b.AddRange(BitConverter.GetBytes(Protocol.ValueType.I32));
                b.AddRange(new byte[2]);
                I(1, 0);
                break;
            case Protocol.ValueType.List: // ITEMS: LIST of STRING, "a" and "b" (u32 length + UTF-8, padded to 4)
                b.AddRange(BitConverter.GetBytes(Protocol.ValueType.String));
                b.AddRange(new byte[2]);
                I(2);
                foreach (var item in new[] { "a", "b" })
                {
                    I(1);
                    b.AddRange(Encoding.UTF8.GetBytes(item));
                    b.AddRange(new byte[3]);
                }
                break;
            case Protocol.ValueType.Path:
                I(2, 2);
                b.AddRange(new byte[] { Protocol.Verb.Move, Protocol.Verb.Line, 0, 0 });
                F(0, 0, 10, 10);
                break;
            default: Assert.Fail($"no test value for value type {vt}"); break;
        }
        return b.ToArray();
    }

    // Minimal command encoder (like ApplyTest): the test does not depend on CommandWriter.
    private sealed class Buf
    {
        private readonly List<byte> _b = new();
        public ReadOnlySpan<byte> Span => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_b);
        public Buf Clear() { _b.Clear(); return this; }

        private Buf Cmd(ushort op, params byte[][] parts)
        {
            var len = parts.Sum(p => p.Length);
            _b.AddRange(BitConverter.GetBytes(op));
            _b.AddRange(BitConverter.GetBytes((ushort)0)); // flags (reserved)
            _b.AddRange(BitConverter.GetBytes((uint)len));
            foreach (var p in parts)
                _b.AddRange(p);
            while (_b.Count % 4 != 0)
                _b.Add(0);
            return this;
        }

        private static byte[] U32(uint v) => BitConverter.GetBytes(v);
        private static byte[] U16(ushort v) => BitConverter.GetBytes(v);

        public Buf Create(uint id, ushort type) => Cmd(Protocol.Op.Create, U32(id), U16(type));
        public Buf Destroy(uint id) => Cmd(Protocol.Op.Destroy, U32(id));
        public Buf Reparent(uint id, uint parent, uint index) => Cmd(Protocol.Op.Reparent, U32(id), U32(parent), U32(index));
        public Buf Set(uint id, ushort prop, ushort vt, byte[] value) => Cmd(Protocol.Op.Set, U32(id), U16(prop), U16(vt), value);
        public Buf Reset() => Cmd(Protocol.Op.Reset);
    }
}
