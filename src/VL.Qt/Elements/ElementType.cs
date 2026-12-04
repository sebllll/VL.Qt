using VL.Qt.Wire;
namespace VL.Qt.Elements
{
    /// <summary>
    /// Element kinds. Values are the CREATE type ids of the command protocol
    /// (<see cref="Protocol.ElementType"/>); the compiler keeps both in sync. <see cref="Item"/> is the protocol's Group.
    /// </summary>
    internal enum ElementType : ushort
    {
        Item = Protocol.ElementType.Group,
        Rectangle = Protocol.ElementType.Rectangle,
        Text = Protocol.ElementType.Text,
        RichText = Protocol.ElementType.RichText,
        Image = Protocol.ElementType.Image,
        Row = Protocol.ElementType.Row,
        Column = Protocol.ElementType.Column,
        Grid = Protocol.ElementType.Grid,
        Flow = Protocol.ElementType.Flow,
        Video = Protocol.ElementType.Video,
        Button = Protocol.ElementType.Button,
        SpinBox = Protocol.ElementType.SpinBox,
        CheckBox = Protocol.ElementType.CheckBox,
        Switch = Protocol.ElementType.Switch,
        RadioButton = Protocol.ElementType.RadioButton,
        RoundButton = Protocol.ElementType.RoundButton,
        ToolButton = Protocol.ElementType.ToolButton,
        DelayButton = Protocol.ElementType.DelayButton,
        Slider = Protocol.ElementType.Slider,
        TextField = Protocol.ElementType.TextField,
        TextArea = Protocol.ElementType.TextArea,
        ComboBox = Protocol.ElementType.ComboBox,
        Dial = Protocol.ElementType.Dial,
        RangeSlider = Protocol.ElementType.RangeSlider,
        Tumbler = Protocol.ElementType.Tumbler,
        ProgressBar = Protocol.ElementType.ProgressBar,
        BusyIndicator = Protocol.ElementType.BusyIndicator,
        PageIndicator = Protocol.ElementType.PageIndicator,
        TabBar = Protocol.ElementType.TabBar,
        TabButton = Protocol.ElementType.TabButton,
        SwipeView = Protocol.ElementType.SwipeView,
        StackView = Protocol.ElementType.StackView,
        Drawer = Protocol.ElementType.Drawer,
        Popup = Protocol.ElementType.Popup,
        Dialog = Protocol.ElementType.Dialog,
        Frame = Protocol.ElementType.Frame,
        Pane = Protocol.ElementType.Pane,
        GroupBox = Protocol.ElementType.GroupBox,
        Page = Protocol.ElementType.Page,
        ScrollView = Protocol.ElementType.ScrollView,
        SplitView = Protocol.ElementType.SplitView,
        Shader = Protocol.ElementType.Shader,
        Qml = Protocol.ElementType.Qml,
        Shape = Protocol.ElementType.Shape,
    }
}
