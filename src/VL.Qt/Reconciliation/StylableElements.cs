using VL.Qt.Elements;

namespace VL.Qt.Reconciliation
{
    /// <summary>
    /// The one list of element classes that take part in the style (not to be confused with <see cref="Styles.IStylable"/>,
    /// the self-made widget). A new widget class is added to <see cref="IsWidget"/>; <c>StylableElementsTests</c> fails
    /// for an element class that is in neither list of the test.
    /// </summary>
    internal static class StylableElements
    {
        /// <summary>
        /// Elements that resolve a style: a <see cref="Container"/> (Group, Row, Column, Grid, Flow, ListView, GridView, TableView, TreeView) merges its own
        /// style over the inherited one and passes the result on; a widget does so and also sends it to QtNative. Every
        /// other element passes the inherited style on.
        /// </summary>
        public static bool ResolvesStyle(Element element) => element is Container || IsWidget(element);

        /// <summary>Widgets (Qt Quick Controls): the resolved style is sent to QtNative as SET_STYLE.</summary>
        public static bool IsWidget(Element element) => element is ButtonBase or RadioButton or DelayButton or SpinBox or CheckBox or Switch or Slider
            or TextField or TextArea or ComboBox or Dial or RangeSlider or Tumbler or ProgressBar or BusyIndicator or PageIndicator
            or TabBar or TabButton or SwipeView or StackView or Drawer or Popup or Dialog
            or Frame or Pane or GroupBox or Page or ScrollView or SplitView
            or Menu or MenuItem or MenuBar or MenuSeparator or ToolSeparator
            or DelegateBase or TreeView;

        /// <summary>
        /// The system dialogs: no style of their own and none inherited, but the base style is sent once, because a dialog that Qt Quick
        /// draws itself is made of the VLQt controls, which draw nothing without a style. They pass the inherited style on.
        /// </summary>
        public static bool TakesBaseStyle(Element element) => element is SystemDialog;
    }
}
