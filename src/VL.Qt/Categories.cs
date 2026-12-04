namespace VL.Qt
{
    /// <summary>
    /// Node browser categories of VL.Qt. Patched nodes in VL.Qt.vl use the same paths.
    /// </summary>
    internal static class Categories
    {
        /// <summary>Renderer and other top-level nodes.</summary>
        internal const string Qt = "Qt";

        /// <summary>Visual building blocks of a designed scene: shapes, text, media, layout containers, effects.</summary>
        internal const string Elements = "Qt.Elements";

        /// <summary>Layout containers: Row, Column, Grid, Flow, Frame, Pane, GroupBox, Page, ScrollView, SplitView and their Spectral
        /// variants.</summary>
        internal const string Layout = "Qt.Elements.Layout";

        /// <summary>Controls for status/debug panels (like ImGui) that are clicked or toggled: Button, RoundButton, ToolButton,
        /// RadioButton, DelayButton, CheckBox, Switch.</summary>
        internal const string WidgetButtons = "Qt.Widgets.Button";

        /// <summary>Controls for status/debug panels (like ImGui) that take a value: Slider, RangeSlider, Dial, TextField, TextArea,
        /// SpinBox, ComboBox, Tumbler.</summary>
        internal const string WidgetInputs = "Qt.Widgets.Input";

        /// <summary>Controls for status/debug panels (like ImGui) that show a state: ProgressBar, BusyIndicator, PageIndicator.</summary>
        internal const string WidgetIndicators = "Qt.Widgets.Indicator";

        /// <summary>Controls that switch between pages or panels: TabBar, TabButton, SwipeView, StackView, Drawer and their Spectral variants.</summary>
        internal const string WidgetNavigation = "Qt.Widgets.Navigation";

        /// <summary>Panels over the window and tips: Popup, Dialog and their Spectral variants, ToolTip.</summary>
        internal const string WidgetPopup = "Qt.Widgets.Popup";

        /// <summary>Menus: Menu, MenuItem, MenuBar and their Spectral variants.</summary>
        internal const string WidgetMenu = "Qt.Widgets.Menu";

        /// <summary>Lines between widgets: ToolSeparator, MenuSeparator.</summary>
        internal const string WidgetSeparator = "Qt.Widgets.Separator";

        /// <summary>System dialogs, native where the platform has them: FileDialog, FolderDialog, ColorDialog, FontDialog, MessageDialog.</summary>
        internal const string WidgetDialogs = "Qt.Widgets.Dialogs";

        /// <summary>Item views that build only the visible rows of a long list: ListView, GridView, TreeView (and FlattenTree in front of it).</summary>
        internal const string WidgetViews = "Qt.Widgets.View";

        /// <summary>Rows with text, icon and indicator for lists and alone: ItemDelegate, CheckDelegate, RadioDelegate, SwitchDelegate.</summary>
        internal const string WidgetDelegates = "Qt.Widgets.Delegate";

        /// <summary>Pointer, touch and wheel input attached to an element.</summary>
        internal const string Interaction = "Qt.Interaction";

        /// <summary>Blur, shadow, color, mask and shader effects attached to an element (Effect pin).</summary>
        internal const string Effects = "Qt.Effects";

        /// <summary>Text styling: TextStyle, FontAxis and FontFeature.</summary>
        internal const string Text = "Qt.Text";

        /// <summary>Builder nodes that create a QtPath step by step (MoveTo, LineTo, AddRect, ...), modelled on Skia.Paths.</summary>
        internal const string Paths = "Qt.Paths";

        /// <summary>Loading, converting, grabbing and writing images.</summary>
        internal const string Images = "Qt.Images";

        /// <summary>Shader element, Sampler and the nodes made from shader files (uniform nodes in the subcategory Uniform).</summary>
        internal const string Shaders = "Qt.Elements.Shaders";

        /// <summary>QmlElement and the nodes made from QML files.</summary>
        internal const string Qml = "Qt.Elements.Qml";
    }
}
