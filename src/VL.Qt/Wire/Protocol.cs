using System.Text;
using VL.Qt.Interop;

namespace VL.Qt.Wire
{
    /// <summary>
    /// Mirror of src/VL.Qt.Native/protocol.h (the wire format, the single source of truth); what the values mean: docs/contributing/protocol.md.
    /// VLQT_&lt;GROUP&gt;_&lt;UPPER_SNAKE&gt; maps to Protocol.&lt;Group&gt;.&lt;PascalCase&gt;, plain defines to Protocol.&lt;PascalCase&gt;.
    /// The unit test ProtocolDriftTests fails on any mismatch in name or value.
    /// </summary>
    internal static class Protocol
    {
        /// <summary>Version of the command protocol and the C ABI of vlqt.h; QtApp refuses a vlqt.dll with another one.</summary>
        public const int AbiVersion = 46;
        public const int CommandAlign = 4;
        /// <summary>Header of a command, a poll record and a resource record: u16 op/event, u16 flags (0, reserved), u32 length.</summary>
        public const int HeaderSize = 8;
        /// <summary>Cap of the payload length of one command (64 MB).</summary>
        public const int MaxCommandPayload = 67108864;
        public const uint RootId = 0;
        /// <summary>Max UTF-8 bytes of a uniform name in <see cref="Op.SetUniforms"/>.</summary>
        public const int UniformNameMax = 255;
        /// <summary>Max elements of a <see cref="ValueType.List"/> value; the decoders of both sides refuse more.</summary>
        public const int ListValueMaxCount = 65536;

        /// <summary>Whether <paramref name="name"/> can be sent as a uniform or QML property name (1..<see cref="UniformNameMax"/> UTF-8 bytes).</summary>
        public static bool IsValidName(string? name)
            => !string.IsNullOrEmpty(name) && Encoding.UTF8.GetByteCount(name) <= UniformNameMax;
        /// <summary>CREATE: u32 id, u16 type (the whole payload).</summary>
        public const int CreatePayload = 6;
        /// <summary>REPARENT: u32 id, u32 parent, u32 index (the whole payload).</summary>
        public const int ReparentPayload = 12;
        /// <summary>BIND: u32 id, u32 feedbackId (the whole payload).</summary>
        public const int BindPayload = 8;
        /// <summary>u32 id, u16 prop, u16 valueType in front of the value of a SET.</summary>
        public const int SetFieldsSize = 8;
        /// <summary>
        /// u32 id, u16 count, u16 flags in front of the entries of SET_STYLE, SET_UNIFORMS, SET_QML_PROPERTIES, SET_EFFECT_CHAIN and
        /// SET_TEXT_STYLES.
        /// </summary>
        public const int ListFieldsSize = 8;
        /// <summary>Entry header of SET_STYLE (u16 field, u8 state, u8 valueType), SET_UNIFORMS and SET_QML_PROPERTIES (u16 valueType, u16 nameLen).</summary>
        public const int EntryHeaderSize = 4;
        /// <summary>Entry header of SET_TEXT_STYLES: u16 slot, u16 field, u8 valueType, 3 x u8 0.</summary>
        public const int TextStyleEntryHeaderSize = 8;
        /// <summary>valueType of a SET_TEXT_STYLES entry whose field becomes unset (inherited); no value follows.</summary>
        public const byte TextStyleUnset = 0;
        /// <summary>First slot of SET_TEXT_STYLES for the styles of runs (SET_RICH_TEXT); 1..12 are the roles.</summary>
        public const ushort TextStyleFirstSpanSlot = 13;
        /// <summary>SET_MODEL: u32 id, u32 editCount in front of the edits.</summary>
        public const int SetModelFieldsSize = 8;
        /// <summary>Edit of SET_MODEL: u32 kind (<see cref="ModelEdit"/>), i32 a, i32 b, i32 c.</summary>
        public const int ModelEditSize = 16;
        /// <summary>SET_RICH_TEXT: u32 id, u32 runCount in front of the runs.</summary>
        public const int RichTextFieldsSize = 8;
        /// <summary>Run of SET_RICH_TEXT: u16 kind, u16 slot, u16 role, u16 0 in front of text and link.</summary>
        public const int RichTextRunHeaderSize = 8;
        /// <summary>Header of an effect chain link: u16 kind, u16 count, u32 bodyLen.</summary>
        public const int EffectChainLinkHeaderSize = 8;
        /// <summary>Part of a SHADER link body after u16 template, u16 shaderCount and the shader ids: 4 x f32 padding, f32 strength.</summary>
        public const int EffectChainLinkShaderFixedSize = 20;
        /// <summary>u32 feedbackId after the header of a poll record, in front of the payload.</summary>
        public const int EventFieldsSize = 4;
        /// <summary>u16 element type, u16 0, u32 count in front of the elements of a <see cref="ValueType.List"/> value.</summary>
        public const int ListValueHeaderSize = 8;
        /// <summary>
        /// f32 pixel size, i32 weight, u8 italic, 3 x u8 0, u32 family length in front of the family of a <see cref="ValueType.Font"/> value.
        /// </summary>
        public const int FontValueHeaderSize = 16;

        /// <summary>Opcodes (u16).</summary>
        internal static class Op
        {
            public const ushort Create = 1;
            public const ushort Destroy = 2;
            public const ushort Reparent = 3;
            public const ushort Set = 4;
            public const ushort Bind = 5;
            public const ushort SetClearColor = 6;
            /// <summary>No payload: destroys every object of the window.</summary>
            public const ushort Reset = 7;
            /// <summary>Resolved widget style: u32 id, u16 count, u16 flags (<see cref="StyleSet"/>), entries.</summary>
            public const ushort SetStyle = 8;
            /// <summary>u32 clear: 1 = clear every frame (the default), 0 = keep the previous frame.</summary>
            public const ushort SetClear = 9;
            /// <summary>u32 <see cref="Space"/> value; C# scales (<see cref="SpaceMapping"/>), QtNative moves the origin.</summary>
            public const ushort SetSpace = 10;
            /// <summary>
            /// ShaderEffect uniforms by name: u32 id, u16 count, u16 <see cref="UniformSet"/> flags, entries (u16 valueType, u16 nameLen,
            /// name, pad 4, value, pad 4). A uniform array is a <see cref="ValueType.List"/> value.
            /// </summary>
            public const ushort SetUniforms = 16;
            /// <summary>Effect chain of an element: u32 id, u16 link count, u16 flags (0), then the links (<see cref="EffectChainLink"/>).</summary>
            public const ushort SetEffectChain = 17;
            /// <summary>Properties of a <see cref="ElementType.Qml"/> element's root by name: entries like <see cref="SetUniforms"/> entries,
            /// and <see cref="ValueType.String"/>, <see cref="ValueType.List"/>, <see cref="ValueType.DateTime"/> and <see cref="ValueType.Font"/>
            /// are allowed.</summary>
            public const ushort SetQmlProperties = 18;
            /// <summary>
            /// Style table of an element: u32 id, u16 count, u16 <see cref="TextStyleSet"/> flags, entries (u16 slot,
            /// u16 <see cref="TextStyleField"/>, u8 valueType, 3 x u8 0, value). Text: slot 0 = Style pin; widget: slot = state.
            /// </summary>
            public const ushort SetTextStyles = 19;
            /// <summary>
            /// Run list of a RICH_TEXT element: u32 id, u32 runCount, runs (u16 <see cref="RichTextRun"/> kind, u16 slot, u16 role,
            /// u16 0, u32 textLen, text, pad 4, u32 linkLen, link, pad 4).
            /// </summary>
            public const ushort SetRichText = 20;
            /// <summary>
            /// Edits of the row model of an item view: u32 id, u32 editCount, edits (u32 <see cref="ModelEdit"/> kind, i32 a, i32 b,
            /// i32 c), each on the rows the edits before it left.
            /// </summary>
            public const ushort SetModel = 21;
        }

        /// <summary>Value types of SET (u16).</summary>
        internal static class ValueType
        {
            public const ushort F32 = 1;
            public const ushort I32 = 2;
            public const ushort Bool = 3;
            public const ushort Color = 4;
            public const ushort Rectf = 5;
            public const ushort Mat4 = 6;
            public const ushort String = 7;
            public const ushort Ref = 8;
            /// <summary>u64, e.g. a resource id (PropertyId.Image).</summary>
            public const ushort U64 = 9;
            /// <summary>2 x f32 (uniform vec2).</summary>
            public const ushort Vec2 = 16;
            /// <summary>3 x f32 (uniform vec3).</summary>
            public const ushort Vec3 = 17;
            /// <summary>4 x f32 (uniform vec4, not premultiplied, unlike <see cref="Color"/>).</summary>
            public const ushort Vec4 = 18;
            /// <summary>2 x i32 (uniform ivec2, <see cref="PropertyId.MeshResolution"/>).</summary>
            public const ushort Ivec2 = 19;
            /// <summary>8 bytes: sampler state of a sampler2D.</summary>
            public const ushort Sampler = 20;
            /// <summary>u32 count, count x (u32 tag, f32 value): variable font axes. SET_TEXT_STYLES only.</summary>
            public const ushort TagF32List = 21;
            /// <summary>u32 count, count x (u32 tag, u32 value): OpenType features. SET_TEXT_STYLES only.</summary>
            public const ushort TagU32List = 22;
            /// <summary>u32 count, count x f32 (Shape points and dash pattern).</summary>
            public const ushort F32Array = 10;
            /// <summary>u32 verbCount, u32 pointCount, verbs (u8, zero padded to 4 bytes), points (2 x f32 each).</summary>
            public const ushort Path = 11;
            /// <summary>
            /// u16 element type, u16 0, u32 count (at most <see cref="ListValueMaxCount"/>), then the elements: fixed-size ones back
            /// to back (Bool: one byte each), a String element as u32 length + UTF-8 + zero padding to 4. QML properties and signal
            /// arguments: F32, I32, Bool, String, Color, Rectf, Vec2, Vec3, Vec4 or DateTime. Uniform arrays (<see cref="Op.SetUniforms"/>
            /// and the uniform entries of a SHADER link): F32, I32, Bool, Vec2, Vec3, Vec4, Color or Mat4.
            /// </summary>
            public const ushort List = 12;
            /// <summary>i64 milliseconds since 1970-01-01 UTC, long.MinValue = no date. QML properties, list elements and signal arguments only.</summary>
            public const ushort DateTime = 13;
            /// <summary>
            /// f32 pixel size, i32 weight (1..1000), u8 italic, 3 x u8 0, u32 family length, family UTF-8 (empty = the default family).
            /// QML properties and signal arguments only.
            /// </summary>
            public const ushort Font = 14;
        }

        /// <summary>Path verbs of <see cref="ValueType.Path"/> (u8).</summary>
        internal static class Verb
        {
            /// <summary>1 point.</summary>
            public const byte Move = 0;
            /// <summary>1 point.</summary>
            public const byte Line = 1;
            /// <summary>2 points: control, end.</summary>
            public const byte Quad = 2;
            /// <summary>3 points: control 1, control 2, end.</summary>
            public const byte Cubic = 3;
            /// <summary>0 points.</summary>
            public const byte Close = 4;
        }

        /// <summary>Element type ids of CREATE (u16). 2, 8 and 16 are removed, keep them unused.</summary>
        internal static class ElementType
        {
            public const ushort Group = 1;
            public const ushort Rectangle = 3;
            public const ushort Text = 4;
            public const ushort Image = 5;
            public const ushort Row = 6;
            public const ushort Column = 7;
            public const ushort Video = 9;
            public const ushort Button = 10;
            /// <summary>QtQuick.Controls SpinBox (SpinBox): EVENT_VALUE i32 on user changes.</summary>
            public const ushort SpinBox = 11;
            /// <summary>QtQuick.Controls CheckBox: EVENT_VALUE bool on user changes.</summary>
            public const ushort CheckBox = 12;
            /// <summary>QtQuick.Controls Switch: EVENT_VALUE bool on user changes.</summary>
            public const ushort Switch = 13;
            /// <summary>QtQuick.Controls Slider: EVENT_VALUE f32 on user changes.</summary>
            public const ushort Slider = 14;
            /// <summary>QtQuick.Controls TextField, single line: EVENT_VALUE string on Enter/focus loss if the text changed.</summary>
            public const ushort TextField = 15;
            /// <summary>Qt Grid positioner: <see cref="PropertyId.Columns"/>, <see cref="PropertyId.Rows"/>,
            /// <see cref="PropertyId.FlowDirection"/>, cell alignment.</summary>
            public const ushort Grid = 17;
            /// <summary>Qt Flow positioner: wraps at its width (or height), line alignment.</summary>
            public const ushort Flow = 18;
            /// <summary>QtQuick.Controls RadioButton, not auto-exclusive: <see cref="EventId.Click"/>; checked through
            /// <see cref="PropertyId.Value"/> (bool).</summary>
            public const ushort RadioButton = 19;
            /// <summary>QtQuick.Controls RoundButton: <see cref="EventId.Click"/> like <see cref="Button"/>.</summary>
            public const ushort RoundButton = 20;
            /// <summary>QtQuick.Controls ToolButton (flat): <see cref="EventId.Click"/> like <see cref="Button"/>.</summary>
            public const ushort ToolButton = 21;
            /// <summary>QtQuick.Controls DelayButton, not checkable: <see cref="EventId.Click"/> on activation,
            /// <see cref="EventId.Value"/> (f32) with the progress 0..1.</summary>
            public const ushort DelayButton = 22;
            /// <summary>QtQuick.Controls TextArea (multi-line) in a ScrollView: <see cref="EventId.Value"/> (string).</summary>
            public const ushort TextArea = 23;
            /// <summary>Own item with .qsb shaders, uniforms by name through <see cref="Op.SetUniforms"/>.</summary>
            public const ushort Shader = 24;
            /// <summary>Loads a user .qml file; properties by name through <see cref="Op.SetQmlProperties"/>, events
            /// <see cref="EventId.QmlProperty"/> and <see cref="EventId.QmlSignal"/>.</summary>
            public const ushort Qml = 25;
            /// <summary>QtQuick.Shapes Shape with one ShapePath: polyline, polygon or path, fill and stroke.</summary>
            public const ushort Shape = 26;
            /// <summary>Own item owning a text document (Html), drawn by Qt's text node: the <see cref="Text"/> properties and
            /// <see cref="PropertyId.TextFormat"/>.</summary>
            public const ushort RichText = 27;
            /// <summary>QtQuick.Controls ComboBox, not editable: model from <see cref="PropertyId.Items"/>,
            /// <see cref="EventId.Value"/> (i32 index) on activated.</summary>
            public const ushort ComboBox = 28;
            /// <summary>QtQuick.Controls Dial: <see cref="EventId.Value"/> (f32) on moved.</summary>
            public const ushort Dial = 29;
            /// <summary>QtQuick.Controls RangeSlider: <see cref="EventId.Value"/> (vec2: first, second) on moved of either handle.</summary>
            public const ushort RangeSlider = 30;
            /// <summary>QtQuick.Controls Tumbler: model from <see cref="PropertyId.Items"/>, <see cref="EventId.Value"/>
            /// (i32 index) on a user move.</summary>
            public const ushort Tumbler = 31;
            /// <summary>
            /// Input handlers 32..40: protocol objects attached to an element by REPARENT (index ignored).
            /// </summary>
            public const ushort HoverHandler = 32;
            /// <summary>Qt TapHandler (ReleaseWithinBounds): <see cref="EventId.Press"/>, <see cref="EventId.Click"/>,
            /// <see cref="EventId.TapCount"/>, <see cref="EventId.LongPress"/>.</summary>
            public const ushort TapHandler = 33;
            /// <summary>Qt PointHandler: <see cref="EventId.Active"/>, <see cref="EventId.Pointer"/> while active.</summary>
            public const ushort PointHandler = 34;
            /// <summary>Qt WheelHandler (target null): <see cref="EventId.Wheel"/>.</summary>
            public const ushort WheelHandler = 35;
            /// <summary>Own QtNative handler (passive grabs): <see cref="EventId.TouchPoints"/>, all points pressed in the item.</summary>
            public const ushort TouchPointsHandler = 36;
            /// <summary>Qt PinchHandler (target null): <see cref="EventId.Active"/>, <see cref="EventId.Pinch"/>; moves nothing.</summary>
            public const ushort PinchHandler = 37;
            /// <summary>Qt DragHandler (target null): <see cref="EventId.Active"/>, <see cref="EventId.Drag"/>; moves the item by its drag offset.</summary>
            public const ushort DragHandler = 38;
            /// <summary>Links of a <see cref="RichText"/> element: <see cref="EventId.LinkHovered"/>, <see cref="EventId.LinkClicked"/>.</summary>
            public const ushort LinkHandler = 39;
            /// <summary>Own QtNative handler (event filter at the item, makes it focusable): <see cref="EventId.Key"/>, <see cref="EventId.Focus"/>.</summary>
            public const ushort KeyHandler = 40;
            // Elements again from 41.
            /// <summary>QtQuick.Controls ProgressBar: display only, no events.</summary>
            public const ushort ProgressBar = 41;
            /// <summary>QtQuick.Controls BusyIndicator: display only, no events.</summary>
            public const ushort BusyIndicator = 42;
            /// <summary>QtQuick.Controls PageIndicator: <see cref="EventId.Value"/> (i32 index) on a click, only while
            /// <see cref="PropertyId.Interactive"/>.</summary>
            public const ushort PageIndicator = 43;
            // Navigation widgets 44..48: widgets with element children, attached by QtNative per type.
            /// <summary>QtQuick.Controls TabBar: the children are the tabs; <see cref="PropertyId.Value"/> i32 current index,
            /// <see cref="EventId.Value"/> (i32) on a user change.</summary>
            public const ushort TabBar = 44;
            /// <summary>QtQuick.Controls TabButton: a tab of a TabBar, no events of its own.</summary>
            public const ushort TabButton = 45;
            /// <summary>QtQuick.Controls SwipeView: the children are the pages; <see cref="PropertyId.Value"/> i32 current index,
            /// <see cref="EventId.Value"/> (i32) on a swipe.</summary>
            public const ushort SwipeView = 46;
            /// <summary>QtQuick.Controls StackView: the children are the pages; <see cref="PropertyId.Value"/> i32 = depth - 1
            /// (push/pop), no events.</summary>
            public const ushort StackView = 47;
            /// <summary>QtQuick.Controls Drawer, a popup in the window overlay: the children are the content;
            /// <see cref="PropertyId.Value"/> bool open, <see cref="EventId.Value"/> (bool) on a user open/close.</summary>
            public const ushort Drawer = 48;
            // Popup widgets 49..50: hosts like the Drawer, drawn in the window overlay.
            /// <summary>QtQuick.Controls Popup at the place of its item: the children are the content; <see cref="PropertyId.Value"/>
            /// bool open, <see cref="EventId.Value"/> (bool) on a close by Qt.</summary>
            public const ushort Popup = 49;
            /// <summary>QtQuick.Controls Dialog centered in the window: the children are the content; <see cref="PropertyId.Value"/>
            /// bool open, <see cref="EventId.Value"/> (bool) on a close by Qt, <see cref="EventId.Dialog"/> per button click and close.</summary>
            public const ushort Dialog = 50;
            /// <summary>Input handler (like 32..40): QtQuick.Controls ToolTip at the item, shown on hover; <see cref="EventId.Value"/>
            /// (bool visible) on change.</summary>
            public const ushort ToolTipHandler = 51;
            // Layout containers 52..57: hosts whose element children lie free in them like in a Group.
            /// <summary>QtQuick.Controls Frame: the children are the content, <see cref="PropertyId.Padding"/>.</summary>
            public const ushort Frame = 52;
            /// <summary>QtQuick.Controls Pane: the children are the content, <see cref="PropertyId.Padding"/>.</summary>
            public const ushort Pane = 53;
            /// <summary>QtQuick.Controls GroupBox: the children are the content, <see cref="PropertyId.Title"/>,
            /// <see cref="PropertyId.Padding"/>.</summary>
            public const ushort GroupBox = 54;
            /// <summary>QtQuick.Controls Page: the children are the content, the header and the footer (<see cref="PropertyId.Header"/>,
            /// <see cref="PropertyId.Footer"/>), <see cref="PropertyId.Title"/>, <see cref="PropertyId.Padding"/>.</summary>
            public const ushort Page = 55;
            /// <summary>QtQuick.Controls ScrollView: the children are the content; <see cref="PropertyId.Value"/> vec2 scroll position,
            /// <see cref="EventId.Value"/> (vec2) on a scroll by the user.</summary>
            public const ushort ScrollView = 56;
            /// <summary>QtQuick.Controls SplitView: the children are the panes; <see cref="PropertyId.Sizes"/>, <see cref="EventId.Value"/>
            /// (f32 array) on a handle drag.</summary>
            public const ushort SplitView = 57;
            // Menu widgets 58..62.
            /// <summary>QtQuick.Controls Menu: a host like the <see cref="Popup"/>, or a submenu of a Menu, or a menu of a MenuBar; the
            /// children are its items; <see cref="PropertyId.Value"/> bool open, <see cref="EventId.Value"/> (bool) on an open or close by Qt.</summary>
            public const ushort Menu = 58;
            /// <summary>QtQuick.Controls MenuItem in a Menu: <see cref="EventId.Click"/> per trigger, <see cref="EventId.Value"/> (bool
            /// checked) on a toggle by the user.</summary>
            public const ushort MenuItem = 59;
            /// <summary>QtQuick.Controls MenuBar in the layout: the children are its Menus; no events.</summary>
            public const ushort MenuBar = 60;
            /// <summary>QtQuick.Controls MenuSeparator in a Menu: display only.</summary>
            public const ushort MenuSeparator = 61;
            /// <summary>QtQuick.Controls ToolSeparator in the layout: display only.</summary>
            public const ushort ToolSeparator = 62;
            // System dialogs 63..67 (QtQuick.Dialogs, native where the platform has one): hosts without a size, no children;
            // PropertyId.Value bool open, EventId.Value (bool false) on a close by the user, EventId.Dialog once per close,
            // EventId.DialogSelection before an accepting close.
            /// <summary>FileDialog: selection list of local paths.</summary>
            public const ushort FileDialog = 63;
            /// <summary>FolderDialog: selection list of one local path.</summary>
            public const ushort FolderDialog = 64;
            /// <summary>ColorDialog: selection color.</summary>
            public const ushort ColorDialog = 65;
            /// <summary>FontDialog: selection font.</summary>
            public const ushort FontDialog = 66;
            /// <summary>MessageDialog: no selection, the clicked button in <see cref="EventId.Dialog"/>.</summary>
            public const ushort MessageDialog = 67;
            /// <summary>Item view (docs/design/item-views.md): QtQuick ListView with reused delegates; the children are the
            /// contents of the delegate slots, child i in slot i. <see cref="Op.SetModel"/>, <see cref="PropertyId.SlotRows"/>,
            /// <see cref="PropertyId.RowHeight"/>, <see cref="PropertyId.Value"/> i32 current row, <see cref="PropertyId.SelectionMode"/>,
            /// <see cref="PropertyId.Selection"/>; <see cref="EventId.ViewSlot"/>, <see cref="EventId.Value"/> i32 on a user change of the
            /// current row, <see cref="EventId.ViewSelection"/>, <see cref="EventId.ViewActivated"/>.</summary>
            public const ushort ListView = 68;
            /// <summary>Item view: QtQuick GridView with reused delegates, the <see cref="ListView"/> path. <see cref="Op.SetModel"/>,
            /// <see cref="PropertyId.SlotRows"/>, <see cref="PropertyId.CellSize"/>, <see cref="PropertyId.Flow"/>,
            /// <see cref="PropertyId.Value"/> i32 current cell, <see cref="PropertyId.SelectionMode"/>, <see cref="PropertyId.Selection"/>;
            /// the events of <see cref="ListView"/>.</summary>
            public const ushort GridView = 69;
            /// <summary>Item view: QtQuick TreeView with reused TreeViewDelegates, the <see cref="ListView"/> path on a tree built from the
            /// depths of <see cref="Op.SetModel"/>; rows are indices into the outline (Items), also of hidden rows. <see cref="PropertyId.SlotRows"/>,
            /// <see cref="PropertyId.RowHeight"/>, <see cref="PropertyId.Indentation"/>, <see cref="PropertyId.Expanded"/>,
            /// <see cref="PropertyId.Value"/> i32 current row, <see cref="PropertyId.SelectionMode"/>, <see cref="PropertyId.Selection"/>, style;
            /// the events of <see cref="ListView"/> and <see cref="EventId.ViewExpanded"/>.</summary>
            public const ushort TreeView = 70;
            /// <summary>Item view: QtQuick TableView with reused delegates, one slot per cell, the <see cref="ListView"/> path with
            /// columns: <see cref="Op.SetModel"/> (rows), <see cref="PropertyId.SlotRows"/>, <see cref="PropertyId.SlotColumns"/>,
            /// <see cref="PropertyId.ColumnCount"/>, <see cref="PropertyId.ColumnWidths"/>, <see cref="PropertyId.RowHeight"/>,
            /// <see cref="PropertyId.ViewLink"/>, <see cref="PropertyId.Value"/> i32 current row, <see cref="PropertyId.CurrentColumn"/>,
            /// <see cref="PropertyId.SelectionMode"/>, <see cref="PropertyId.Selection"/>; the events of <see cref="ListView"/>,
            /// <see cref="EventId.ViewSlotColumn"/> and <see cref="EventId.ViewCurrentColumn"/>.</summary>
            public const ushort TableView = 71;
            /// <summary>QtQuick.Controls HorizontalHeaderView that follows the <see cref="TableView"/> of the same
            /// <see cref="PropertyId.ViewLink"/> (syncView): <see cref="PropertyId.ColumnCount"/> sections and
            /// <see cref="PropertyId.HeaderTitles"/>; no children.</summary>
            public const ushort HorizontalHeaderView = 72;
            /// <summary>QtQuick.Controls VerticalHeaderView, like <see cref="HorizontalHeaderView"/> for the rows.</summary>
            public const ushort VerticalHeaderView = 73;
            /// <summary>Delegate widget (docs/contributing/protocol.md "Delegates"): QtQuick.Controls ItemDelegate, <see cref="EventId.Click"/>
            /// like <see cref="Button"/>. The delegates take <see cref="PropertyId.Text"/>, <see cref="PropertyId.Image"/> (the icon),
            /// <see cref="PropertyId.Enabled"/> and <see cref="PropertyId.Highlighted"/>.</summary>
            public const ushort ItemDelegate = 74;
            /// <summary>QtQuick.Controls CheckDelegate: <see cref="PropertyId.Value"/> bool checked, <see cref="EventId.Value"/> bool on a
            /// toggle by the user.</summary>
            public const ushort CheckDelegate = 75;
            /// <summary>QtQuick.Controls RadioDelegate, not auto-exclusive: <see cref="EventId.Click"/>, checked through
            /// <see cref="PropertyId.Value"/> bool like <see cref="RadioButton"/>.</summary>
            public const ushort RadioDelegate = 76;
            /// <summary>QtQuick.Controls SwitchDelegate: <see cref="PropertyId.Value"/> bool checked, <see cref="EventId.Value"/> bool on a
            /// toggle by the user.</summary>
            public const ushort SwitchDelegate = 77;
            /// <summary>QtQuick.Controls SwipeDelegate: <see cref="PropertyId.LeftAction"/>, <see cref="PropertyId.RightAction"/>,
            /// <see cref="PropertyId.SwipeBehavior"/>, <see cref="PropertyId.Close"/>; <see cref="EventId.LeftAction"/> and
            /// <see cref="EventId.RightAction"/> when a swipe completes, <see cref="EventId.Value"/> (f32) the swipe position -1..1.</summary>
            public const ushort SwipeDelegate = 78;
        }

        /// <summary>
        /// Property ids of SET (u16): 1..255 common to all items, the blocks from 256 per element type (block table:
        /// docs/contributing/protocol.md). 832 is <see cref="MultiEffectKey"/>, not settable by SET.
        /// </summary>
        internal static class PropertyId
        {
            /// <summary>vec2 (w, h), logical pixels; position comes from <see cref="Anchor"/> + <see cref="Transform"/>.</summary>
            public const ushort Size = 1;
            public const ushort Transform = 2;
            public const ushort Opacity = 3;
            /// <summary>bool, the Enabled pin (default true): false takes the item out of the scene.</summary>
            public const ushort Visible = 4;
            public const ushort Clip = 5;
            /// <summary>i32 Qt::Alignment: point of the item at its parent's origin, pivot of <see cref="Transform"/>.</summary>
            public const ushort Anchor = 6;
            /// <summary>bool: draw the element in the window's debug overlay (not recursive).</summary>
            public const ushort Debug = 7;
            public const ushort Color = 256;
            public const ushort Radius = 257;
            public const ushort BorderColor = 258;
            public const ushort BorderWidth = 259;
            public const ushort Text = 512;
            public const ushort FontFamily = 513;
            public const ushort FontSize = 514;
            public const ushort FontWeight = 515;
            public const ushort FontItalic = 516;
            public const ushort HorizontalAlignment = 517;
            public const ushort VerticalAlignment = 518;
            public const ushort WrapMode = 519;
            public const ushort Elide = 520;
            public const ushort LineHeight = 521;
            public const ushort LetterSpacing = 522;
            public const ushort FontSizeMode = 523;
            /// <summary>i32, Text and Rich Text: 0 distance field (default), 1 curve, 2 native.</summary>
            public const ushort RenderType = 524;
            /// <summary>i32, Rich Text: 0 plain text, 1 Html (default).</summary>
            public const ushort TextFormat = 525;
            public const ushort Source = 544;
            public const ushort FillMode = 545;
            public const ushort Smooth = 546;
            /// <summary>u64 image resource id, 0 = no image.</summary>
            public const ushort Image = 547;
            public const ushort Spacing = 576;
            /// <summary>f32, Row, Column, Grid, Flow (default 0); Frame, Pane, GroupBox, Page, ScrollView: &lt; 0 = the style's (default -1).</summary>
            public const ushort Padding = 577;
            public const ushort ChildAlignment = 578;
            /// <summary>i32, Grid: column count, &lt;= 0 = from <see cref="Rows"/> and the child count (default 3).</summary>
            public const ushort Columns = 579;
            /// <summary>i32, Grid: row count, &lt;= 0 = from <see cref="Columns"/> and the child count (default 0).</summary>
            public const ushort Rows = 580;
            /// <summary>i32, Grid and Flow: 0 left to right (default), 1 top to bottom.</summary>
            public const ushort FlowDirection = 581;
            public const ushort AutoSize = 640;
            public const ushort Playing = 672;
            public const ushort Loop = 673;
            public const ushort PlaybackRate = 674;
            public const ushort Volume = 675;
            public const ushort KeepLastFrame = 676;
            /// <summary>u64 audio tap resource id (<see cref="ResourceKind.AudioTap"/>), 0 = none: Qt's own output plays.</summary>
            public const ushort AudioTap = 677;
            public const ushort Enabled = 704;
            public const ushort AutoRepeat = 705;
            /// <summary>Value of a value input in the element's value type (SpinBox, ComboBox, Tumbler, PageIndicator, TabBar,
            /// SwipeView, StackView i32; CheckBox/Switch, Drawer, Popup, Dialog, Menu (open), MenuItem (checked) bool; Slider, Dial,
            /// ProgressBar f32; RangeSlider vec2; ScrollView vec2 scroll position in logical pixels; TextField, TextArea string).</summary>
            public const ushort Value = 706;
            /// <summary>SpinBox i32 (default int.MinValue), Slider, Dial, RangeSlider, ProgressBar (from) f32 (default 0).</summary>
            public const ushort Minimum = 707;
            /// <summary>SpinBox i32 (default int.MaxValue), Slider, Dial, RangeSlider, ProgressBar (to) f32 (default 1).</summary>
            public const ushort Maximum = 708;
            /// <summary>SpinBox i32 (default 1), Slider, Dial, RangeSlider f32 (default 0 = continuous).</summary>
            public const ushort Step = 709;
            /// <summary>bool, SpinBox: the value can be typed; TextField, TextArea: not read-only (default true).</summary>
            public const ushort Editable = 710;
            /// <summary>i32 Qt::Orientation, Slider, RangeSlider, SwipeView, SplitView: 1 horizontal (default), 2 vertical; ToolSeparator:
            /// default 2 vertical.</summary>
            public const ushort Orientation = 711;
            /// <summary>string, TextField, TextArea placeholder text shown while empty (default empty).</summary>
            public const ushort Placeholder = 712;
            /// <summary>f32 seconds, DelayButton: hold time until activation (default 0.3).</summary>
            public const ushort Delay = 713;
            /// <summary>bool, TextArea: wrap at word boundaries or anywhere (default true); Dial: wrap past Max (default false);
            /// Tumbler: wrap (default true).</summary>
            public const ushort Wrap = 714;
            /// <summary>i32 Dial input mode: 0 circular (default), 1 horizontal, 2 vertical.</summary>
            public const ushort InputMode = 715;
            /// <summary><see cref="ValueType.List"/> of <see cref="ValueType.String"/>, ComboBox and Tumbler model (default empty);
            /// the current index follows as <see cref="Value"/>.</summary>
            public const ushort Items = 716;
            /// <summary>i32 &gt;= 1, Tumbler (default 5).</summary>
            public const ushort VisibleItemCount = 717;
            /// <summary>bool, ProgressBar: busy animation instead of the value (default false).</summary>
            public const ushort Indeterminate = 718;
            /// <summary>bool, BusyIndicator: shown and animated (default true).</summary>
            public const ushort Running = 719;
            /// <summary>i32 &gt;= 0, PageIndicator: number of pages (default 0).</summary>
            public const ushort Count = 720;
            /// <summary>bool, PageIndicator: a click on a dot sends <see cref="EventId.Value"/> (default false); SwipeView:
            /// swiping (default true); Drawer: edge drag and close on Escape or a press outside (default true).</summary>
            public const ushort Interactive = 721;
            /// <summary>i32 Qt::Edge, Drawer: 1 top, 2 left (default), 4 right, 8 bottom.</summary>
            public const ushort Edge = 722;
            /// <summary>bool, dims the window and blocks input below it: Drawer and Dialog (default true), Popup (default false).</summary>
            public const ushort Modal = 723;
            /// <summary>i32 Qt Popup closePolicy, Popup and Dialog: 0x10 close on Escape | 0x01 close on a press outside
            /// (default 0x11), 0 = only <see cref="Value"/> closes.</summary>
            public const ushort ClosePolicy = 724;
            /// <summary>string, Dialog, GroupBox, Page: title in the header, empty = no header (default empty); Menu: its entry in a
            /// MenuBar or a Menu (default empty); system dialogs: window title, empty = the platform's.</summary>
            public const ushort Title = 725;
            /// <summary>i32 Qt standard buttons (<see cref="Elements.DialogButton"/> values), Dialog: the buttons of the footer
            /// (default Ok | Cancel), 0 = no footer; MessageDialog: its buttons (default Ok).</summary>
            public const ushort StandardButtons = 726;
            /// <summary>i32, Page: index of the header among the element children, -1 = none (default -1).</summary>
            public const ushort Header = 727;
            /// <summary>i32, Page: index of the footer among the element children, -1 = none (default -1).</summary>
            public const ushort Footer = 728;
            /// <summary>i32 Qt::ScrollBarPolicy, ScrollView: 0 as needed (default), 1 always off, 2 always on.</summary>
            public const ushort HorizontalScrollBar = 729;
            /// <summary>i32 Qt::ScrollBarPolicy, ScrollView: 0 as needed (default), 1 always off, 2 always on.</summary>
            public const ushort VerticalScrollBar = 730;
            /// <summary>i32, ScrollView: 0 ScrollBar (default), 1 ScrollIndicator.</summary>
            public const ushort ScrollBarKind = 731;
            /// <summary>f32 array, SplitView: preferred size of each pane in child order along <see cref="Orientation"/> (logical pixels);
            /// a missing entry or one &lt;= 0 = Qt's (implicit size, the last pane fills); empty = Qt's distribution (default).</summary>
            public const ushort Sizes = 732;
            /// <summary>bool, MenuItem: a trigger toggles <see cref="Value"/> (bool checked) (default false).</summary>
            public const ushort Checkable = 736;
            // 737..745 are reserved for the menu widgets.
            // System dialogs 746..755; they also take Title, StandardButtons, Text, Color (start color) and the font properties
            // (start font). 753..755 are reserved.
            /// <summary>i32, FileDialog: 0 open one file (default), 1 open several files, 2 save.</summary>
            public const ushort FileMode = 746;
            /// <summary><see cref="ValueType.List"/> of <see cref="ValueType.String"/>, FileDialog: name filters like
            /// "Images (*.png *.jpg)", the first is selected (default empty = all files).</summary>
            public const ushort NameFilters = 747;
            /// <summary>string, FileDialog and FolderDialog: local path of the start folder, empty = the platform's (default).</summary>
            public const ushort CurrentFolder = 748;
            /// <summary>string, FileDialog: local path or file name selected at the start (save: the suggested name).</summary>
            public const ushort SelectedFile = 749;
            /// <summary>bool, ColorDialog: alpha can be edited (default false).</summary>
            public const ushort ShowAlpha = 750;
            /// <summary>string, MessageDialog: text below <see cref="Text"/> (default empty).</summary>
            public const ushort InformativeText = 751;
            /// <summary>string, MessageDialog: text behind a details button (default empty = no button).</summary>
            public const ushort DetailedText = 752;
            // Item views 756..767.
            /// <summary>LIST of I32, TreeView: the expanded items, indices into the outline, any order; an item without children or under a
            /// collapsed one is kept and shows expanded once it can (default none); no <see cref="EventId.ViewExpanded"/> echo.</summary>
            public const ushort Expanded = 756;
            /// <summary>LIST of I32, ListView and GridView: per slot the row its child was built for (-1 = none); a slot shows its child only
            /// while it shows that row.</summary>
            public const ushort SlotRows = 757;
            /// <summary>f32 &gt;= 0, ListView and TreeView: height of every row, logical pixels (default 40); 0 = each row is as high as its content.</summary>
            public const ushort RowHeight = 758;
            /// <summary>i32 <see cref="Protocol.SelectionMode"/>, ListView and GridView: what taps and keys select (default Single).</summary>
            public const ushort SelectionMode = 759;
            /// <summary>LIST of I32, ListView and GridView: the selected rows, any order, rows outside the model ignored (default none); no
            /// <see cref="EventId.ViewSelection"/> echo.</summary>
            public const ushort Selection = 760;
            /// <summary>vec2 &gt; 0, GridView: size of every cell, logical pixels (default 100 x 100).</summary>
            public const ushort CellSize = 761;
            /// <summary>i32, GridView: 0 fills rows from left to right (default), 1 fills columns from top to bottom.</summary>
            public const ushort Flow = 762;
            // 763 is reserved for GridView, 765 for TreeView.
            /// <summary>f32 &gt;= 0, TreeView: the indentation of each level of depth, logical pixels (default 20).</summary>
            public const ushort Indentation = 764;
            /// <summary>i32 key, TableView and the header views: a table has the key it is found under, a header view the key of the table
            /// it follows (syncView); 0 = none. The keys are unique per process, the link is made when both exist.</summary>
            public const ushort ViewLink = 766;
            /// <summary>i32 &gt;= 0, TableView: number of columns (default 0); header views: number of sections (columns or rows) they
            /// show (default 0).</summary>
            public const ushort ColumnCount = 767;
            // 768 (ReportPosition, Hover handler position) is reserved: positions come from the Point handler only.
            /// <summary>i32 Qt::MouseButtons, Tap + Point + Drag handler (default left button).</summary>
            public const ushort AcceptedButtons = 769;
            /// <summary>i32 QInputDevice::DeviceTypes, Tap + Point + Wheel + Drag + Touch Points + Pinch handler (default: Qt's = all).</summary>
            public const ushort AcceptedDevices = 770;
            /// <summary>bool, Drag handler: moves the item by its drag offset (default true).</summary>
            public const ushort MovesElement = 771;
            /// <summary>i32, Drag handler: 0 both axes (default), 1 x only, 2 y only.</summary>
            public const ushort DragAxis = 772;
            /// <summary>rectf, Drag handler: minX, minY, maxX, maxY of the drag offset in logical pixels, ±infinity = no limit.</summary>
            public const ushort DragLimits = 773;
            /// <summary>i32 &gt;= 2, Pinch handler (default 2).</summary>
            public const ushort MinimumPointCount = 774;
            /// <summary>i32 &gt;= 2, Pinch handler (default 2).</summary>
            public const ushort MaximumPointCount = 775;
            /// <summary>bool, Touch Points handler: ignore presses an element on top grabs (default true).</summary>
            public const ushort Occlusion = 776;
            /// <summary>bool, Key handler: a press inside the item gives it the keyboard focus (default true).</summary>
            public const ushort FocusOnPress = 777;
            /// <summary>bool, Key handler: the change from false to true gives the item the keyboard focus (default false).</summary>
            public const ushort TakeFocus = 778;
            /// <summary>f32 seconds, ToolTip handler: hides the tip after this time (default 0 = until the hover ends). The ToolTip
            /// handler also takes <see cref="Text"/>, <see cref="Delay"/> (default 0.5) and <see cref="Value"/> (bool visible).</summary>
            public const ushort Timeout = 779;
            // Delegate widgets 780..789: ItemDelegate .. SwipeDelegate also take Text, Image (the icon), Enabled and (not SwipeDelegate) Value.
            /// <summary>bool, delegates: draws the delegate as the current row, its frame tinted with the TrackFill color (default false).</summary>
            public const ushort Highlighted = 780;
            /// <summary>string, SwipeDelegate: the label of the action behind the row on the left (revealed by swiping right); empty =
            /// that side cannot be swiped (default empty).</summary>
            public const ushort LeftAction = 781;
            /// <summary>string, SwipeDelegate: the label of the action behind the row on the right (revealed by swiping left); empty =
            /// that side cannot be swiped (default empty).</summary>
            public const ushort RightAction = 782;
            /// <summary>i32 <see cref="Protocol.SwipeBehavior"/>, SwipeDelegate: what the delegate does when a swipe completes (default
            /// StayOpen).</summary>
            public const ushort SwipeBehavior = 783;
            /// <summary>i32 counter, SwipeDelegate: a new value closes the swipe (animated back to position 0).</summary>
            public const ushort Close = 784;
            // Table views 790..799; 794..799 are reserved.
            /// <summary>f32 array, TableView: width of each column in logical pixels, &gt; 0 (a column without an entry has the default
            /// width of 100).</summary>
            public const ushort ColumnWidths = 790;
            /// <summary>LIST of STRING, header views: the title of each section (a section without an entry has an empty one).</summary>
            public const ushort HeaderTitles = 791;
            /// <summary>i32, TableView: the current column, -1 = none (default); no <see cref="EventId.ViewCurrentColumn"/> echo.</summary>
            public const ushort CurrentColumn = 792;
            /// <summary>LIST of I32, TableView: per slot the column its child was built for (-1 = none); a slot shows its child only
            /// while it shows that row (<see cref="SlotRows"/>) and that column.</summary>
            public const ushort SlotColumns = 793;
            /// <summary>u64 shader resource id (<see cref="ResourceKind.Shader"/>, stage fragment), 0 = none.</summary>
            public const ushort FragmentShader = 896;
            /// <summary>u64 shader resource id (stage vertex), 0 = Qt's default vertex shader.</summary>
            public const ushort VertexShader = 897;
            /// <summary>bool, Shader: premultiplied alpha blending (default true).</summary>
            public const ushort Blending = 898;
            /// <summary>ivec2, Shader: grid subdivisions x, y &gt;= 1 (default 1, 1).</summary>
            public const ushort MeshResolution = 899;
            /// <summary>string, QmlElement: absolute path of the .qml file, empty = nothing loaded; a new path forgets the property values.</summary>
            public const ushort QmlSource = 928;
            /// <summary>i32, QmlElement: counter, a new value reloads the same file.</summary>
            public const ushort QmlReload = 929;
            /// <summary>f32 array, x,y pairs, logical pixels (Shape).</summary>
            public const ushort ShapePoints = 960;
            /// <summary>bool, close the point list (Shape).</summary>
            public const ushort ShapeClosed = 961;
            /// <summary>path, verbs + points, logical pixels (Shape).</summary>
            public const ushort ShapePath = 962;
            /// <summary>color, fill color (Shape).</summary>
            public const ushort ShapeFill = 963;
            /// <summary>color, stroke color (Shape).</summary>
            public const ushort ShapeStrokeColor = 964;
            /// <summary>f32, &lt; 0 = no stroke (Shape).</summary>
            public const ushort ShapeStrokeWidth = 965;
            /// <summary>i32, 0 Flat, 1 Square, 2 Round (Shape).</summary>
            public const ushort ShapeCap = 966;
            /// <summary>i32, 0 Miter, 1 Bevel, 2 Round (Shape).</summary>
            public const ushort ShapeJoin = 967;
            /// <summary>f32, miter limit (Shape).</summary>
            public const ushort ShapeMiterLimit = 968;
            /// <summary>f32 array, empty = solid; stroke-width units (Shape).</summary>
            public const ushort ShapeDash = 969;
            /// <summary>f32, stroke-width units (Shape).</summary>
            public const ushort ShapeDashOffset = 970;
            /// <summary>f32, 0..1 (Shape).</summary>
            public const ushort ShapeTrimStart = 971;
            /// <summary>f32, 0..1 (Shape).</summary>
            public const ushort ShapeTrimEnd = 972;
            /// <summary>f32, trim offset (Shape).</summary>
            public const ushort ShapeTrimOffset = 973;
            /// <summary>i32, 0 NonZero, 1 EvenOdd (Shape).</summary>
            public const ushort ShapeFillRule = 974;
        }

        /// <summary>Keys of the MULTI entries of <see cref="Op.SetEffectChain"/> (u16, 833..855): the values of one MultiEffect run, Qt defaults.</summary>
        internal static class MultiEffectKey
        {
            // 832 unused.
            /// <summary>bool (default false).</summary>
            public const ushort BlurEnabled = 833;
            /// <summary>f32 0..1.</summary>
            public const ushort Blur = 834;
            /// <summary>i32 pixels (default 32); switches shaders.</summary>
            public const ushort BlurMax = 835;
            /// <summary>f32 (default 0).</summary>
            public const ushort BlurMultiplier = 836;
            /// <summary>bool (default false).</summary>
            public const ushort ShadowEnabled = 837;
            /// <summary>color (default black).</summary>
            public const ushort ShadowColor = 838;
            /// <summary>f32 logical pixels.</summary>
            public const ushort ShadowHorizontalOffset = 839;
            /// <summary>f32 logical pixels.</summary>
            public const ushort ShadowVerticalOffset = 840;
            /// <summary>f32 0..1 (default 1).</summary>
            public const ushort ShadowBlur = 841;
            /// <summary>f32 (default 1).</summary>
            public const ushort ShadowScale = 842;
            /// <summary>f32 -1..1.</summary>
            public const ushort Brightness = 843;
            /// <summary>f32 -1..1.</summary>
            public const ushort Contrast = 844;
            /// <summary>f32 -1..1.</summary>
            public const ushort Saturation = 845;
            /// <summary>f32 0..1.</summary>
            public const ushort Colorization = 846;
            /// <summary>color (default red).</summary>
            public const ushort ColorizationColor = 847;
            /// <summary>bool autoPaddingEnabled (default true).</summary>
            public const ushort AutoPadding = 848;
            /// <summary>rectf paddingRect in logical pixels (x left, y top, w right, h bottom), with AutoPadding off.</summary>
            public const ushort PaddingRect = 849;
            /// <summary>ref: mask element object, 0 = no mask.</summary>
            public const ushort MaskSource = 850;
            /// <summary>f32 0..1 (default 0).</summary>
            public const ushort MaskThresholdMin = 851;
            /// <summary>f32 0..1 (default 0).</summary>
            public const ushort MaskSpreadAtMin = 852;
            /// <summary>f32 0..1 (default 1).</summary>
            public const ushort MaskThresholdMax = 853;
            /// <summary>f32 0..1 (default 0).</summary>
            public const ushort MaskSpreadAtMax = 854;
            /// <summary>bool (default false).</summary>
            public const ushort MaskInverted = 855;
        }

        /// <summary>Link kinds of <see cref="Op.SetEffectChain"/> (u16).</summary>
        internal static class EffectChainLink
        {
            /// <summary>One MultiEffect run: entries u16 key
            /// (<see cref="MultiEffectKey.BlurEnabled"/>..<see cref="MultiEffectKey.MaskInverted"/>), u16 value type, value.</summary>
            public const ushort Multi = 1;
            /// <summary>Filter shader link: template, shader ids, padding, strength (Pyramid radius), uniform entries like SET_UNIFORMS
            /// (<see cref="ValueType.List"/> for an array included).</summary>
            public const ushort Shader = 2;
        }

        /// <summary>Pass templates of a shader link (u16); the passes: docs/contributing/protocol.md.</summary>
        internal static class EffectTemplate
        {
            /// <summary>One pass of the shader over the input; shader ids [fragment].</summary>
            public const ushort Single = 1;
            /// <summary>The shader twice (passIndex 0, then 1); [fragment].</summary>
            public const ushort TwoPass = 2;
            /// <summary>Prefilter, pyramid stages, composite (strength = radius in DIP); [prefilter, composite].</summary>
            public const ushort Pyramid = 3;
        }

        /// <summary>SET_UNIFORMS flags (u16, bit mask).</summary>
        internal static class UniformSet
        {
            /// <summary>Empty the element's uniform table before applying the entries (full send).</summary>
            public const ushort Clear = 1;
        }

        /// <summary>SET_STYLE flags (u16, bit mask).</summary>
        internal static class StyleSet
        {
            /// <summary>Empty the element's style table before applying the entries (full send).</summary>
            public const ushort Clear = 1;
        }

        /// <summary>Style states (u8 of a SET_STYLE entry); rank and fallback: docs/contributing/protocol.md.</summary>
        internal static class StyleState
        {
            public const byte Normal = 0;
            public const byte Hovered = 1;
            public const byte Pressed = 2;
            public const byte Disabled = 3;
            public const byte Checked = 4;
        }

        /// <summary>Style fields (u16 of a SET_STYLE entry). Value type per field: protocol.h.</summary>
        internal static class StyleField
        {
            public const ushort FrameColor = 1;
            public const ushort BorderColor = 2;
            public const ushort IndicatorColor = 4;
            public const ushort TrackColor = 5;
            public const ushort TrackFillColor = 6;
            public const ushort FrameRadius = 32;
            public const ushort FrameBorderWidth = 33;
            public const ushort FramePaddingX = 34;
            public const ushort FramePaddingY = 35;
            public const ushort FrameMinWidth = 36;
            public const ushort FrameMinHeight = 37;
            public const ushort IndicatorSize = 96;
            public const ushort IndicatorRadius = 97;
            public const ushort IndicatorBorderWidth = 98;
            public const ushort TrackThickness = 128;
            public const ushort TrackRadius = 129;
        }

        /// <summary>SET_TEXT_STYLES flags (u16, bit mask).</summary>
        internal static class TextStyleSet
        {
            /// <summary>Empty every slot of the element's style table before applying the entries (full send).</summary>
            public const ushort Clear = 1;
        }

        /// <summary>Fields of a SET_TEXT_STYLES entry (u16). Value type per field: protocol.h; lengths in logical pixels.</summary>
        internal static class TextStyleField
        {
            public const ushort FontFamily = 1;
            public const ushort FontSize = 2;
            public const ushort Weight = 3;
            public const ushort Italic = 4;
            public const ushort Color = 5;
            public const ushort LineHeight = 6;
            public const ushort LetterSpacing = 7;
            public const ushort Underline = 8;
            public const ushort Strikeout = 9;
            public const ushort VariableAxes = 10;
            public const ushort Features = 11;
        }

        /// <summary>Kinds of a SET_MODEL edit (u32).</summary>
        internal static class ModelEdit
        {
            /// <summary>a = row count.</summary>
            public const uint Reset = 1;
            /// <summary>a = at, b = count &gt; 0.</summary>
            public const uint Insert = 2;
            /// <summary>a = at, b = count &gt; 0.</summary>
            public const uint Remove = 3;
            /// <summary>a = from, b = to (index of the first moved row after the move, != from), c = count &gt; 0.</summary>
            public const uint Move = 4;
        }

        /// <summary>SELECTION_MODE of an item view (i32): what taps and keys select.</summary>
        internal static class SelectionMode
        {
            /// <summary>Nothing; the selection from <see cref="PropertyId.Selection"/> is still kept.</summary>
            public const int None = 0;
            /// <summary>One row: a tap or a key move selects the current row.</summary>
            public const int Single = 1;
            /// <summary>A tap or Space toggles a row; key moves select nothing.</summary>
            public const int Multi = 2;
            /// <summary>A tap selects one row, Ctrl+tap toggles, Shift+tap or Shift+key selects the range from the anchor.</summary>
            public const int Extended = 3;
        }

        /// <summary>SWIPE_BEHAVIOR of a SwipeDelegate (i32): what it does when a swipe completes.</summary>
        internal static class SwipeBehavior
        {
            /// <summary>The delegate stays open until <see cref="PropertyId.Close"/> or until the user swipes back.</summary>
            public const int StayOpen = 0;
            /// <summary>The delegate closes by itself right after the action event.</summary>
            public const int CloseAfterAction = 1;
        }

        /// <summary>Kinds of a SET_RICH_TEXT run (u16).</summary>
        internal static class RichTextRun
        {
            public const ushort Span = 1;
            public const ushort Paragraph = 2;
            public const ushort LineBreak = 3;
        }

        /// <summary>
        /// Roles of a RICH_TEXT element (u16): slot of the role's style in SET_TEXT_STYLES (slot 0 = Style pin). Public mirror:
        /// <see cref="Elements.TextRole"/>.
        /// </summary>
        internal static class TextRole
        {
            public const ushort Strong = 1;
            public const ushort Emphasis = 2;
            public const ushort H1 = 3;
            public const ushort H2 = 4;
            public const ushort H3 = 5;
            public const ushort H4 = 6;
            public const ushort H5 = 7;
            public const ushort H6 = 8;
            public const ushort Code = 9;
            public const ushort Link = 10;
            public const ushort Quote = 11;
            public const ushort ListItem = 12;
        }

        /// <summary>Event ids of the poll buffer (u16). Payloads: protocol.h; meaning: docs/contributing/protocol.md.</summary>
        internal static class EventId
        {
            public const ushort Measured = 1;
            public const ushort SceneBounds = 2;
            public const ushort Hover = 3;
            public const ushort Press = 4;
            public const ushort Click = 5;
            public const ushort Pointer = 6;
            public const ushort Media = 7;
            /// <summary>feedbackId 0 (the window itself); 28 bytes: f32 x, y, w, h, u32 flags (<see cref="WindowState"/>), f32 client x, y.</summary>
            public const ushort WindowGeometry = 8;
            /// <summary>UTF-8 error text of the element (no terminator), empty = cleared.</summary>
            public const ushort Error = 9;
            /// <summary>u32 tapCount, Tap handler.</summary>
            public const ushort TapCount = 10;
            /// <summary>u32 long presses, Tap handler.</summary>
            public const ushort LongPress = 11;
            /// <summary>u8 0/1, Point, Drag and Pinch handler.</summary>
            public const ushort Active = 12;
            /// <summary>2 x f32 notches (angleDelta / 120), Wheel handler.</summary>
            public const ushort Wheel = 13;
            /// <summary>2 x f32 translation of the drag (parent space, logical pixels), Drag handler.</summary>
            public const ushort Drag = 14;
            /// <summary>u32 count, then per point u32 id, f32 x, f32 y (item-local), f32 pressure, f32 w, f32 h; Touch Points handler.</summary>
            public const ushort TouchPoints = 15;
            /// <summary>6 x f32 scale, rotation (degrees, clockwise), translation x, y, pivot x, y (parent space); Pinch handler.</summary>
            public const ushort Pinch = 16;
            /// <summary>User change of a value input: u16 value type (<see cref="ValueType"/>: I32, F32, Bool, String, Vec2 or F32Array), u16 0,
            /// value encoded like SET.</summary>
            public const ushort Value = 17;
            /// <summary>A root property that QML changed: u16 name length, u16 value type, name, padding to 4, value like SET (the types of
            /// <see cref="Op.SetQmlProperties"/>, <see cref="ValueType.List"/> included).</summary>
            public const ushort QmlProperty = 18;
            /// <summary>A root signal: u16 name length, u16 argument count, name, padding to 4, count x (u16 value type, u16 0, value, padding).</summary>
            public const ushort QmlSignal = 19;
            /// <summary>UTF-8 address of the link under the mouse (no terminator), empty = no link; on change; Link handler.</summary>
            public const ushort LinkHovered = 20;
            /// <summary>UTF-8 address of the clicked link (no terminator), one record per click; Link handler.</summary>
            public const ushort LinkClicked = 21;
            /// <summary>i32 key (Qt::Key), u32 modifiers (Qt::KeyboardModifiers), u32 flags (<see cref="KeyRecordFlags"/>);
            /// one record per key event; Key handler.</summary>
            public const ushort Key = 22;
            /// <summary>u8 0/1: the item (or an item inside it) has the keyboard focus of a focused window or scene; on change; Key handler.</summary>
            public const ushort Focus = 23;
            /// <summary>u32 button (Qt standard button, 0 = none: Escape or a press outside), u32 result (<see cref="DialogResult"/>);
            /// Dialog: one record per button click and per close by Qt; system dialogs: one record per close (MessageDialog: the
            /// clicked button, the others 0).</summary>
            public const ushort Dialog = 24;
            // 25 is reserved.
            /// <summary>u16 value type, u16 0, the value as in <see cref="Op.SetQmlProperties"/>; system dialogs: what the user picked,
            /// once per accepting close, before its <see cref="Dialog"/> record. FileDialog, FolderDialog: list of strings (local
            /// paths); ColorDialog: color; FontDialog: font.</summary>
            public const ushort DialogSelection = 26;
            /// <summary>i32 slot, i32 row (-1 = pooled, -2 = the slot's delegate is gone); ListView and GridView: a delegate slot shows another row,
            /// one record per slot that changed since the last poll (only the latest row).</summary>
            public const ushort ViewSlot = 27;
            /// <summary>count x i32, the selected rows in ascending order (count = payload length / 4, 0 = none); ListView and GridView: after a
            /// user change of the selection (tap, keys), one record per poll with the latest selection.</summary>
            public const ushort ViewSelection = 28;
            /// <summary>i32 row; ListView and GridView: a tap without Ctrl or Shift or Enter on a row, one record per activation.</summary>
            public const ushort ViewActivated = 29;
            /// <summary>u32 count; SwipeDelegate: the swipe to the left action completed (Qt: swipe opened), one record per poll with the
            /// number since the last poll. The swipe position goes as <see cref="Value"/> f32 -1..1 (negative = the right action shows).</summary>
            public const ushort LeftAction = 30;
            /// <summary>u32 count; SwipeDelegate: the swipe to the right action completed, like <see cref="LeftAction"/>.</summary>
            public const ushort RightAction = 31;
            /// <summary>count x i32, the expanded items in ascending order, indices into the outline (count = payload length / 4, 0 = none);
            /// TreeView: after a user change (a tap on the indicator, the keys), one record per poll with the latest state.</summary>
            public const ushort ViewExpanded = 32;
            /// <summary>i32 slot, i32 column; TableView: the column the slot's delegate shows (-1 = pooled, -2 = gone), one record per slot
            /// that changed since the last poll, in the same poll as the <see cref="ViewSlot"/> record of the row and before it.</summary>
            public const ushort ViewSlotColumn = 33;
            /// <summary>i32 column; TableView: the user's tap or the Left and Right keys made another column current, one record per poll
            /// with the latest.</summary>
            public const ushort ViewCurrentColumn = 34;
        }

        /// <summary>Result of an <see cref="EventId.Dialog"/> record (u32).</summary>
        internal static class DialogResult
        {
            /// <summary>The dialog stays open (Apply, Reset, Help, Discard).</summary>
            public const uint None = 0;
            /// <summary>Closed by a button of the accept or yes role (Ok, Save, Yes, Retry, Ignore).</summary>
            public const uint Accepted = 1;
            /// <summary>Closed by a button of the reject or no role (Cancel, Close, No, Abort), Escape or a press outside.</summary>
            public const uint Rejected = 2;
        }

        /// <summary>Flags of an <see cref="EventId.Key"/> record (u32 bit mask); a press without flags is the first press of a key.</summary>
        internal static class KeyRecordFlags
        {
            /// <summary>Key release, else a press.</summary>
            public const uint Release = 1;
            /// <summary>A press or release the system repeats while the key is held.</summary>
            public const uint AutoRepeat = 2;
        }

        /// <summary>Flags of EVENT_WINDOW_GEOMETRY (u32 bit mask).</summary>
        internal static class WindowState
        {
            public const uint Minimized = 1;
            public const uint Maximized = 2;
            public const uint Fullscreen = 4;
            public const uint Visible = 8;
        }

        /// <summary>Window modes: bit mask of vlqt_window_set_mode (Borderless, Fullscreen).</summary>
        internal static class WindowMode
        {
            public const uint Borderless = 1;
            public const uint Fullscreen = 2;
        }

        /// <summary>Spaces of <see cref="Op.SetSpace"/>, the order of <see cref="VL.Qt.Space"/>.</summary>
        internal static class Space
        {
            public const uint Normalized = 0;
            public const uint Dip = 1;
            public const uint DipTopLeft = 2;
            public const uint PixelTopLeft = 3;
        }

        /// <summary>Values of <see cref="PropertyId.FillMode"/> (i32), the order of <see cref="VL.Qt.Elements.FillMode"/>.
        /// Video does not take <see cref="Tile"/>.</summary>
        internal static class FillMode
        {
            public const int Stretch = 0;
            public const int Fit = 1;
            public const int Crop = 2;
            public const int Tile = 3;
        }

        /// <summary>Pointer events of vlqt_offscreen_send_pointer (QtTexture input), not part of the command buffer.</summary>
        internal static class Pointer
        {
            public const int Press = 1;
            public const int Move = 2;
            public const int Release = 3;
            /// <summary>The pointer left the texture or its window (hover ends); x/y ignored.</summary>
            public const int Leave = 4;
            /// <summary>Touch/pen: the system cancelled the point (TouchCancel).</summary>
            public const int Cancel = 5;
        }

        /// <summary>Pointing devices of vlqt_offscreen_send_pointer. Pen is delivered as a stylus, as in a window on Windows.</summary>
        internal static class PointerDevice
        {
            public const int Mouse = 0;
            public const int Touch = 1;
            public const int Pen = 2;
        }

        /// <summary>Key event types of vlqt_offscreen_send_key.</summary>
        internal static class KeyEvent
        {
            public const int Press = 1;
            public const int Release = 2;
        }

        /// <summary>Resource kinds of vlqt_res_create.</summary>
        internal static class ResourceKind
        {
            /// <summary>Image from a file or pixels (vlqt_image_load / vlqt_image_set_pixels), texture on the process device.</summary>
            public const int Image = 2;
            /// <summary>CPU copy of an element (vlqt_snapshot_start / vlqt_snapshot_read), no texture.</summary>
            public const int Snapshot = 3;
            /// <summary>.qsb shader of one stage (vlqt_shader_load), for Shader.</summary>
            public const int Shader = 4;
            /// <summary>Sound of a Video as float samples (vlqt_audio_tap_init / vlqt_audio_tap_read).</summary>
            public const int AudioTap = 5;
        }

        /// <summary>Audio tap (docs/contributing/protocol.md): flags of <see cref="Native.vlqt_audio_tap_state.flags"/> and the init limits.</summary>
        internal static class AudioTap
        {
            /// <summary>A Video element (player) writes into the tap.</summary>
            public const int Attached = 1;
            /// <summary>That player is playing (buffers are expected).</summary>
            public const int Playing = 2;
            public const int MaxChannels = 8;
            public const int MinSampleRate = 8000;
            public const int MaxSampleRate = 384000;
        }

        /// <summary>Shader stages of vlqt_shader_load.</summary>
        internal static class ShaderStage
        {
            public const int Vertex = 1;
            public const int Fragment = 2;
        }

        /// <summary>Flags of vlqt_image_load.</summary>
        internal static class ImageLoadFlags
        {
            /// <summary>Generate mipmaps after the upload (+33 % VRAM).</summary>
            public const uint Mipmaps = 1;
            /// <summary>The worker also keeps a preview of at most 256 px for editor tooltips (vlqt_image_read_preview).</summary>
            public const uint Preview = 2;
        }

        /// <summary>Upload path of vlqt_image_load / vlqt_image_set_pixels (int).</summary>
        internal static class ImageUpload
        {
            /// <summary>A file takes the worker path, pixels the main-thread path (the default).</summary>
            public const int Auto = 0;
            /// <summary>Stripes within the frame budget through an offscreen frame of the main thread.</summary>
            public const int MainThread = 1;
            /// <summary>Textures created in a worker, pixels copied through a staging texture.</summary>
            public const int Worker = 2;
        }

        /// <summary>Resource states (u8 of ResourceEventId.State, return value of vlqt_res_wait).</summary>
        internal static class ResourceState
        {
            public const byte Pending = 1;
            public const byte Decoding = 2;
            public const byte Uploading = 3;
            public const byte Ready = 4;
            public const byte Failed = 5;
            /// <summary>Never sent: the host released the id before.</summary>
            public const byte Released = 6;
        }

        /// <summary>Event ids of the resource status queue (u16), vlqt_res_poll: u16 event, u16 len, u64 id, payload.</summary>
        internal static class ResourceEventId
        {
            /// <summary>u8 state (<see cref="ResourceState"/>).</summary>
            public const ushort State = 1;
            /// <summary>UTF-8 error text, before STATE Failed.</summary>
            public const ushort Error = 2;
            /// <summary>u32 width, u32 height, u32 format, u64 uploaded bytes, before STATE Ready.</summary>
            public const ushort Info = 3;
            /// <summary>UTF-8 warning text, at most one per resource (e.g. 16 bit / float reduced to 8 bit).</summary>
            public const ushort Warning = 4;
        }
    }
}