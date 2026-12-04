using System;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Lib.Collections;
using VL.Qt.Elements;
using VL.Qt.Paths;
using VL.Qt.Wire;
using P = VL.Qt.Wire.Protocol.PropertyId;
using Rectangle = VL.Qt.Elements.Rectangle;

namespace VL.Qt.Reconciliation
{
    /// <summary>
    /// Property diff: per element type one hand-written method that compares the previous description
    /// with the new one and writes a SET only for values that changed. A just created object is compared
    /// against a default instance of its type, so only non-default values are sent (Qt defaults = element
    /// defaults). No reflection, no allocation in the steady state.
    /// <para>
    /// Units → Qt logical pixels only via the <see cref="SpaceMapping"/> of the scene (angles, opacity, scale factors and
    /// other ratios unchanged). A length is written again when the unit scale changed, whether or not its value did.
    /// </para>
    /// One per reconciler.
    /// </summary>
    internal sealed class PropertyDiff
    {
        private static readonly Group s_group = new();
        private static readonly Rectangle s_rectangle = new();
        private static readonly Text s_text = new();
        private static readonly Image s_image = new();
        private static readonly Row s_row = new();
        private static readonly Column s_column = new();
        private static readonly Grid s_grid = new();
        private static readonly Flow s_flow = new();
        private static readonly Video s_video = new();
        private static readonly Button s_button = new();
        private static readonly RoundButton s_roundButton = new();
        private static readonly ToolButton s_toolButton = new();
        private static readonly RadioButton s_radioButton = new();
        private static readonly DelayButton s_delayButton = new();
        private static readonly SpinBox s_spinBox = new();
        private static readonly CheckBox s_checkBox = new();
        private static readonly Switch s_switch = new();
        private static readonly Slider s_slider = new();
        private static readonly TextField s_textField = new();
        private static readonly TextArea s_textArea = new();
        private static readonly ComboBox s_comboBox = new();
        private static readonly Dial s_dial = new();
        private static readonly RangeSlider s_rangeSlider = new();
        private static readonly Tumbler s_tumbler = new();
        private static readonly ProgressBar s_progressBar = new();
        private static readonly BusyIndicator s_busyIndicator = new();
        private static readonly PageIndicator s_pageIndicator = new();
        private static readonly TabBar s_tabBar = new();
        private static readonly TabButton s_tabButton = new();
        private static readonly SwipeView s_swipeView = new();
        private static readonly StackView s_stackView = new();
        private static readonly Drawer s_drawer = new();
        private static readonly Popup s_popup = new();
        private static readonly Dialog s_dialog = new();
        private static readonly Frame s_frame = new();
        private static readonly Pane s_pane = new();
        private static readonly GroupBox s_groupBox = new();
        private static readonly Page s_page = new();
        private static readonly ScrollView s_scrollView = new();
        private static readonly SplitView s_splitView = new();
        private static readonly Menu s_menu = new();
        private static readonly MenuItem s_menuItem = new();
        private static readonly MenuBar s_menuBar = new();
        private static readonly MenuSeparator s_menuSeparator = new();
        private static readonly ToolSeparator s_toolSeparator = new();
        private static readonly FileDialog s_fileDialog = new();
        private static readonly FolderDialog s_folderDialog = new();
        private static readonly ColorDialog s_colorDialog = new();
        private static readonly FontDialog s_fontDialog = new();
        private static readonly MessageDialog s_messageDialog = new();
        private static readonly Shader s_shader = new();
        private static readonly QmlElement s_qml = new();
        private static readonly Shape s_shape = new();
        private static readonly ListView s_listView = new();
        private static readonly GridView s_gridView = new();
        private static readonly TreeView s_treeView = new();
        private static readonly TableView s_tableView = new();
        private static readonly HorizontalHeaderView s_horizontalHeaderView = new();
        private static readonly VerticalHeaderView s_verticalHeaderView = new();
        private static readonly ItemDelegate s_itemDelegate = new();
        private static readonly CheckDelegate s_checkDelegate = new();
        private static readonly RadioDelegate s_radioDelegate = new();
        private static readonly SwitchDelegate s_switchDelegate = new();
        private static readonly SwipeDelegate s_swipeDelegate = new();

        private static Element DefaultOf(ElementType type) => type switch
        {
            ElementType.Rectangle => s_rectangle,
            ElementType.Text or ElementType.RichText => s_text,
            ElementType.Image => s_image,
            ElementType.Row => s_row,
            ElementType.Column => s_column,
            ElementType.Grid => s_grid,
            ElementType.Flow => s_flow,
            ElementType.Video => s_video,
            ElementType.Button => s_button,
            ElementType.RoundButton => s_roundButton,
            ElementType.ToolButton => s_toolButton,
            ElementType.RadioButton => s_radioButton,
            ElementType.DelayButton => s_delayButton,
            ElementType.SpinBox => s_spinBox,
            ElementType.CheckBox => s_checkBox,
            ElementType.Switch => s_switch,
            ElementType.Slider => s_slider,
            ElementType.TextField => s_textField,
            ElementType.TextArea => s_textArea,
            ElementType.ComboBox => s_comboBox,
            ElementType.Dial => s_dial,
            ElementType.RangeSlider => s_rangeSlider,
            ElementType.Tumbler => s_tumbler,
            ElementType.ProgressBar => s_progressBar,
            ElementType.BusyIndicator => s_busyIndicator,
            ElementType.PageIndicator => s_pageIndicator,
            ElementType.TabBar => s_tabBar,
            ElementType.TabButton => s_tabButton,
            ElementType.SwipeView => s_swipeView,
            ElementType.StackView => s_stackView,
            ElementType.Drawer => s_drawer,
            ElementType.Popup => s_popup,
            ElementType.Dialog => s_dialog,
            ElementType.Frame => s_frame,
            ElementType.Pane => s_pane,
            ElementType.GroupBox => s_groupBox,
            ElementType.Page => s_page,
            ElementType.ScrollView => s_scrollView,
            ElementType.SplitView => s_splitView,
            ElementType.Menu => s_menu,
            ElementType.MenuItem => s_menuItem,
            ElementType.MenuBar => s_menuBar,
            ElementType.MenuSeparator => s_menuSeparator,
            ElementType.ToolSeparator => s_toolSeparator,
            ElementType.FileDialog => s_fileDialog,
            ElementType.FolderDialog => s_folderDialog,
            ElementType.ColorDialog => s_colorDialog,
            ElementType.FontDialog => s_fontDialog,
            ElementType.MessageDialog => s_messageDialog,
            ElementType.Shader => s_shader,
            ElementType.Qml => s_qml,
            ElementType.Shape => s_shape,
            ElementType.ListView => s_listView,
            ElementType.GridView => s_gridView,
            ElementType.TreeView => s_treeView,
            ElementType.TableView => s_tableView,
            ElementType.HorizontalHeaderView => s_horizontalHeaderView,
            ElementType.VerticalHeaderView => s_verticalHeaderView,
            ElementType.ItemDelegate => s_itemDelegate,
            ElementType.CheckDelegate => s_checkDelegate,
            ElementType.RadioDelegate => s_radioDelegate,
            ElementType.SwitchDelegate => s_switchDelegate,
            ElementType.SwipeDelegate => s_swipeDelegate,
            _ => s_group,
        };

        private readonly ICommandSink _sink;
        // Mapping and rescale flag of the current Write call; the Diff methods read them.
        private SpaceMapping _mapping = SpaceMapping.Default;
        private bool _rescale;

        /// <param name="sink">Target of the SETs.</param>
        public PropertyDiff(ICommandSink sink)
        {
            _sink = sink;
        }

        /// <summary>
        /// Writes the SETs for the properties of <paramref name="next"/> that differ from <paramref name="previous"/>
        /// (null = just created, send all non-default values) to the object <paramref name="id"/>. Lengths are converted
        /// with <paramref name="mapping"/> and all written again when <paramref name="rescale"/> is set. Called before
        /// REPARENT for new objects.
        /// </summary>
        public void Write(uint id, Element? previous, Element next, in SpaceMapping mapping, bool rescale)
        {
            _mapping = mapping;
            _rescale = rescale;
            bool created = previous is null;
            var prev = previous ?? DefaultOf(next.Type);

            DiffCommon(id, prev, next);

            switch (next.Type)
            {
                case ElementType.Rectangle: DiffRectangle(id, (Rectangle)prev, (Rectangle)next); break;
                case ElementType.Text or ElementType.RichText: DiffText(id, created, (Text)prev, (Text)next); break;
                case ElementType.Image: DiffImage(id, (Image)prev, (Image)next); break;
                case ElementType.Video: DiffVideo(id, (Video)prev, (Video)next); break;
                case ElementType.Button or ElementType.RoundButton or ElementType.ToolButton:
                    DiffAutoSize(id, ((ButtonBase)prev).AutoSize, ((ButtonBase)next).AutoSize);
                    DiffButton(id, (ButtonBase)prev, (ButtonBase)next);
                    break;
                case ElementType.RadioButton:
                    DiffAutoSize(id, ((RadioButton)prev).AutoSize, ((RadioButton)next).AutoSize);
                    DiffRadioButton(id, (RadioButton)prev, (RadioButton)next);
                    break;
                case ElementType.DelayButton:
                    DiffAutoSize(id, ((DelayButton)prev).AutoSize, ((DelayButton)next).AutoSize);
                    DiffDelayButton(id, (DelayButton)prev, (DelayButton)next);
                    break;
                case ElementType.SpinBox:
                    DiffAutoSize(id, ((SpinBox)prev).AutoSize, ((SpinBox)next).AutoSize);
                    DiffSpinBox(id, (SpinBox)prev, (SpinBox)next);
                    break;
                case ElementType.CheckBox:
                    DiffAutoSize(id, ((CheckBox)prev).AutoSize, ((CheckBox)next).AutoSize);
                    DiffToggle(id, ((CheckBox)prev).Value, ((CheckBox)next).Value, ((CheckBox)prev).Enabled, ((CheckBox)next).Enabled);
                    break;
                case ElementType.Switch:
                    DiffAutoSize(id, ((Switch)prev).AutoSize, ((Switch)next).AutoSize);
                    DiffToggle(id, ((Switch)prev).Value, ((Switch)next).Value, ((Switch)prev).Enabled, ((Switch)next).Enabled);
                    break;
                case ElementType.Slider:
                    DiffAutoSize(id, ((Slider)prev).AutoSize, ((Slider)next).AutoSize);
                    DiffSlider(id, (Slider)prev, (Slider)next);
                    break;
                case ElementType.TextField:
                    DiffAutoSize(id, ((TextField)prev).AutoSize, ((TextField)next).AutoSize);
                    DiffTextField(id, (TextField)prev, (TextField)next);
                    break;
                case ElementType.TextArea:
                    DiffAutoSize(id, ((TextArea)prev).AutoSize, ((TextArea)next).AutoSize);
                    DiffTextArea(id, (TextArea)prev, (TextArea)next);
                    break;
                case ElementType.ComboBox:
                    DiffAutoSize(id, ((ComboBox)prev).AutoSize, ((ComboBox)next).AutoSize);
                    DiffComboBox(id, (ComboBox)prev, (ComboBox)next);
                    break;
                case ElementType.Dial:
                    DiffAutoSize(id, ((Dial)prev).AutoSize, ((Dial)next).AutoSize);
                    DiffDial(id, (Dial)prev, (Dial)next);
                    break;
                case ElementType.RangeSlider:
                    DiffAutoSize(id, ((RangeSlider)prev).AutoSize, ((RangeSlider)next).AutoSize);
                    DiffRangeSlider(id, (RangeSlider)prev, (RangeSlider)next);
                    break;
                case ElementType.Tumbler:
                    DiffAutoSize(id, ((Tumbler)prev).AutoSize, ((Tumbler)next).AutoSize);
                    DiffTumbler(id, (Tumbler)prev, (Tumbler)next);
                    break;
                case ElementType.ProgressBar:
                    DiffAutoSize(id, ((ProgressBar)prev).AutoSize, ((ProgressBar)next).AutoSize);
                    DiffProgressBar(id, (ProgressBar)prev, (ProgressBar)next);
                    break;
                case ElementType.BusyIndicator:
                    DiffAutoSize(id, ((BusyIndicator)prev).AutoSize, ((BusyIndicator)next).AutoSize);
                    DiffBusyIndicator(id, (BusyIndicator)prev, (BusyIndicator)next);
                    break;
                case ElementType.PageIndicator:
                    DiffAutoSize(id, ((PageIndicator)prev).AutoSize, ((PageIndicator)next).AutoSize);
                    DiffPageIndicator(id, (PageIndicator)prev, (PageIndicator)next);
                    break;
                case ElementType.TabBar:
                    DiffAutoSize(id, ((TabBar)prev).AutoSize, ((TabBar)next).AutoSize);
                    DiffEnabled(id, ((TabBar)prev).Enabled, ((TabBar)next).Enabled);
                    break;
                case ElementType.TabButton:
                    var ptb = (TabButton)prev; var ntb = (TabButton)next;
                    DiffAutoSize(id, ptb.AutoSize, ntb.AutoSize);
                    DiffTextEnabled(id, ptb.Text, ntb.Text, ptb.Enabled, ntb.Enabled);
                    break;
                case ElementType.SwipeView:
                    DiffAutoSize(id, ((SwipeView)prev).AutoSize, ((SwipeView)next).AutoSize);
                    DiffSwipeView(id, (SwipeView)prev, (SwipeView)next);
                    break;
                case ElementType.StackView:
                    DiffAutoSize(id, ((StackView)prev).AutoSize, ((StackView)next).AutoSize);
                    DiffEnabled(id, ((StackView)prev).Enabled, ((StackView)next).Enabled);
                    break;
                case ElementType.Drawer:
                    DiffAutoSize(id, ((Drawer)prev).AutoSize, ((Drawer)next).AutoSize);
                    DiffDrawer(id, (Drawer)prev, (Drawer)next);
                    break;
                case ElementType.Popup:
                    DiffAutoSize(id, ((Popup)prev).AutoSize, ((Popup)next).AutoSize);
                    DiffPopup(id, (Popup)prev, (Popup)next);
                    break;
                case ElementType.Dialog:
                    DiffAutoSize(id, ((Dialog)prev).AutoSize, ((Dialog)next).AutoSize);
                    DiffDialog(id, (Dialog)prev, (Dialog)next);
                    break;
                case ElementType.Frame:
                    var pfr = (Frame)prev; var nfr = (Frame)next;
                    DiffAutoSize(id, pfr.AutoSize, nfr.AutoSize);
                    DiffPadding(id, pfr.Padding, nfr.Padding);
                    DiffEnabled(id, pfr.Enabled, nfr.Enabled);
                    break;
                case ElementType.Pane:
                    var ppa = (Pane)prev; var npa = (Pane)next;
                    DiffAutoSize(id, ppa.AutoSize, npa.AutoSize);
                    DiffPadding(id, ppa.Padding, npa.Padding);
                    DiffEnabled(id, ppa.Enabled, npa.Enabled);
                    break;
                case ElementType.GroupBox:
                    var pgb = (GroupBox)prev; var ngb = (GroupBox)next;
                    DiffAutoSize(id, pgb.AutoSize, ngb.AutoSize);
                    if (pgb.Title != ngb.Title)
                        _sink.SetString(id, P.Title, ngb.Title);
                    DiffPadding(id, pgb.Padding, ngb.Padding);
                    DiffEnabled(id, pgb.Enabled, ngb.Enabled);
                    break;
                case ElementType.Page:
                    var ppg = (Page)prev; var npg = (Page)next;
                    DiffAutoSize(id, ppg.AutoSize, npg.AutoSize);
                    if (ppg.Title != npg.Title)
                        _sink.SetString(id, P.Title, npg.Title);
                    DiffPadding(id, ppg.Padding, npg.Padding);
                    DiffEnabled(id, ppg.Enabled, npg.Enabled);
                    break;
                case ElementType.ScrollView:
                    DiffAutoSize(id, ((ScrollView)prev).AutoSize, ((ScrollView)next).AutoSize);
                    DiffScrollView(id, (ScrollView)prev, (ScrollView)next);
                    break;
                case ElementType.SplitView:
                    var psv = (SplitView)prev; var nsv = (SplitView)next;
                    DiffAutoSize(id, psv.AutoSize, nsv.AutoSize);
                    if (psv.Orientation != nsv.Orientation)
                        _sink.SetI32(id, P.Orientation, (int)nsv.Orientation);
                    DiffEnabled(id, psv.Enabled, nsv.Enabled);
                    break;
                case ElementType.Menu:
                    DiffAutoSize(id, ((Menu)prev).AutoSize, ((Menu)next).AutoSize);
                    DiffMenu(id, (Menu)prev, (Menu)next);
                    break;
                case ElementType.MenuItem:
                    DiffAutoSize(id, ((MenuItem)prev).AutoSize, ((MenuItem)next).AutoSize);
                    DiffMenuItem(id, (MenuItem)prev, (MenuItem)next);
                    break;
                case ElementType.MenuBar:
                    DiffAutoSize(id, ((MenuBar)prev).AutoSize, ((MenuBar)next).AutoSize);
                    DiffEnabled(id, ((MenuBar)prev).Enabled, ((MenuBar)next).Enabled);
                    break;
                case ElementType.MenuSeparator:
                    DiffAutoSize(id, ((MenuSeparator)prev).AutoSize, ((MenuSeparator)next).AutoSize);
                    break;
                case ElementType.ToolSeparator:
                    var pts = (ToolSeparator)prev; var nts = (ToolSeparator)next;
                    DiffAutoSize(id, pts.AutoSize, nts.AutoSize);
                    if (pts.Orientation != nts.Orientation)
                        _sink.SetI32(id, P.Orientation, (int)nts.Orientation);
                    break;
                case ElementType.FileDialog or ElementType.FolderDialog or ElementType.ColorDialog or ElementType.FontDialog
                    or ElementType.MessageDialog:
                    DiffSystemDialog(id, created, (SystemDialog)prev, (SystemDialog)next);
                    break;
                case ElementType.Row:
                    var pr = (Row)prev; var nr = (Row)next;
                    DiffAutoSize(id, pr.AutoSize, nr.AutoSize);
                    DiffLayout(id, pr.Spacing, nr.Spacing, pr.Padding, nr.Padding, (int)pr.ChildAlignment, (int)nr.ChildAlignment);
                    break;
                case ElementType.Column:
                    var pc = (Column)prev; var nc = (Column)next;
                    DiffAutoSize(id, pc.AutoSize, nc.AutoSize);
                    DiffLayout(id, pc.Spacing, nc.Spacing, pc.Padding, nc.Padding, (int)pc.ChildAlignment, (int)nc.ChildAlignment);
                    break;
                case ElementType.Grid:
                    DiffAutoSize(id, ((Grid)prev).AutoSize, ((Grid)next).AutoSize);
                    DiffGrid(id, (Grid)prev, (Grid)next);
                    break;
                case ElementType.Flow:
                    DiffAutoSize(id, ((Flow)prev).AutoSize, ((Flow)next).AutoSize);
                    DiffFlow(id, (Flow)prev, (Flow)next);
                    break;
                case ElementType.Shader:
                    DiffAutoSize(id, ((Shader)prev).AutoSize, ((Shader)next).AutoSize);
                    DiffShader(id, (Shader)prev, (Shader)next);
                    break;
                case ElementType.Shape: DiffShape(id, (Shape)prev, (Shape)next); break;
                case ElementType.ListView: DiffListView(id, created, (ListView)prev, (ListView)next); break;
                case ElementType.TreeView: DiffTreeView(id, created, (TreeView)prev, (TreeView)next); break;
                case ElementType.GridView: DiffGridView(id, created, (GridView)prev, (GridView)next); break;
                case ElementType.TableView: DiffTableView(id, created, (TableView)prev, (TableView)next); break;
                case ElementType.HorizontalHeaderView or ElementType.VerticalHeaderView:
                    DiffHeaderView(id, created, (HeaderView)prev, (HeaderView)next);
                    break;
                case ElementType.ItemDelegate or ElementType.CheckDelegate or ElementType.RadioDelegate or ElementType.SwitchDelegate
                    or ElementType.SwipeDelegate:
                    DiffDelegate(id, (DelegateBase)prev, (DelegateBase)next);
                    break;
                case ElementType.Qml:
                    DiffAutoSize(id, ((QmlElement)prev).AutoSize, ((QmlElement)next).AutoSize);
                    DiffQml(id, (QmlElement)prev, (QmlElement)next);
                    break;
                default:
                    DiffAutoSize(id, ((Group)prev).AutoSize, ((Group)next).AutoSize);
                    break;
            }
        }

        /// <summary>
        /// QmlElement: Source, the reload counter, then the properties by name: only the entries that changed since the
        /// previous description. A new Source or Reload sends all of them again (QtNative has a new instance, protocol.h "QmlElement");
        /// a key that is gone from the dictionary is not reset in QML.
        /// </summary>
        private void DiffQml(uint id, QmlElement p, QmlElement n)
        {
            bool sourceChanged = p.Source != n.Source;
            if (sourceChanged)
                _sink.SetString(id, P.QmlSource, n.Source);
            bool reloaded = p.Reload != n.Reload;
            if (reloaded)
                _sink.SetI32(id, P.QmlReload, n.Reload);
            QmlPropertyWriter.Write(_sink, id, n.Properties, sourceChanged || reloaded ? null : p.Properties, _mapping, _rescale);
        }

        /// <summary>
        /// Common item properties. Size, Anchor and Transform are sent as they are, also for children of Row/Column
        /// (there the layout places them and QtNative uses the anchor only as pivot, protocol.h "Geometry"). Visible is the Enabled pin; QtNative
        /// still hides the children of a Shader itself (drawn through their layers). Opacity 0 = not drawn, input stays.
        /// </summary>
        private void DiffCommon(uint id, Element p, Element n)
        {
            if (_rescale || p.Size != n.Size)
                _sink.SetVec2(id, P.Size, _mapping.ToQt(n.Size.X), _mapping.ToQt(n.Size.Y));

            if (p.Opacity != n.Opacity)
                _sink.SetF32(id, P.Opacity, n.Opacity);

            if (p.Clip != n.Clip)
                _sink.SetBool(id, P.Clip, n.Clip);

            if (p.Debug != n.Debug)
                _sink.SetBool(id, P.Debug, n.Debug);

            if (p.Visible != n.Visible)
                _sink.SetBool(id, P.Visible, n.Visible);

            // Transform and Anchor are sent separately; QtNative resolves the anchor against the item's actual size
            // (follows Auto Size, layout and Size changes without a resend from here). Every TRANSFORM resets a drag
            // offset (pin wins), so it is only sent on change.
            if (_rescale || !Same(p.Transform, n.Transform))
                _sink.SetMat4(id, P.Transform, _mapping.ToQt(n.Transform));
            if (p.Anchor != n.Anchor)
            {
                int pa = Geometry.ToQtAlignment(p.Anchor), na = Geometry.ToQtAlignment(n.Anchor);
                if (pa != na)
                    _sink.SetI32(id, P.Anchor, na);
            }
        }
        private void DiffRectangle(uint id, Rectangle p, Rectangle n)
        {
            if (p.Fill != n.Fill)
                _sink.SetColor(id, P.Color, n.Fill);
            if (_rescale || p.Radius != n.Radius)
                _sink.SetF32(id, P.Radius, _mapping.ToQt(n.Radius));
            if (p.StrokeColor != n.StrokeColor)
                _sink.SetColor(id, P.BorderColor, n.StrokeColor);
            if (_rescale || p.StrokeWidth != n.StrokeWidth)
                _sink.SetF32(id, P.BorderWidth, _mapping.ToQt(n.StrokeWidth));
        }

        // Reused for the converted points and dash pattern of DiffShape and the sizes of a SplitView, so a change allocates nothing per frame.
        private float[] _floatBuffer = Array.Empty<float>();

        /// <summary>
        /// Shape. The geometry (points or path) is sent when its reference and its content changed or the unit scale did; every
        /// coordinate goes through the mapping.
        /// QtNative takes dash and dash offset in stroke-width units, so both are divided by the stroke width and the dash is sent again
        /// when the stroke width changes. A stroke width of 0 is sent as -1 (no stroke).
        /// </summary>
        private void DiffShape(uint id, Shape p, Shape n)
        {
            if (n.Path is { } path)
            {
                if (_rescale || p.Path is null || (!ReferenceEquals(p.Path, path) && !p.Path.ContentEquals(path)))
                    SendShapePath(id, path);
            }
            else if (_rescale || p.Path is not null
                || (!ReferenceEquals(p.Points, n.Points) && !SpreadEquality.SameContent(p.Points, n.Points)))
                SendShapePoints(id, n.Points);

            if (p.Closed != n.Closed)
                _sink.SetBool(id, P.ShapeClosed, n.Closed);
            if (p.Fill != n.Fill)
                _sink.SetColor(id, P.ShapeFill, n.Fill);
            if (p.StrokeColor != n.StrokeColor)
                _sink.SetColor(id, P.ShapeStrokeColor, n.StrokeColor);

            bool widthChanged = p.StrokeWidth != n.StrokeWidth;
            if (_rescale || widthChanged)
                _sink.SetF32(id, P.ShapeStrokeWidth, n.StrokeWidth > 0 ? _mapping.ToQt(n.StrokeWidth) : -1);

            if (p.Cap != n.Cap)
                _sink.SetI32(id, P.ShapeCap, (int)n.Cap);
            if (p.Join != n.Join)
                _sink.SetI32(id, P.ShapeJoin, (int)n.Join);
            if (p.MiterLimit != n.MiterLimit)
                _sink.SetF32(id, P.ShapeMiterLimit, n.MiterLimit);

            // Without a stroke the divisor is irrelevant; it is 1 so that the pattern stays finite.
            float unit = n.StrokeWidth > 0 ? n.StrokeWidth : 1;
            if ((widthChanged && (n.Dash.Count > 0 || p.Dash.Count > 0))
                || (!ReferenceEquals(p.Dash, n.Dash) && !SpreadEquality.SameContent(p.Dash, n.Dash)))
                SendShapeDash(id, n.Dash, unit);
            if (widthChanged || p.DashOffset != n.DashOffset)
                _sink.SetF32(id, P.ShapeDashOffset, n.DashOffset / unit);

            if (p.TrimStart != n.TrimStart)
                _sink.SetF32(id, P.ShapeTrimStart, n.TrimStart);
            if (p.TrimEnd != n.TrimEnd)
                _sink.SetF32(id, P.ShapeTrimEnd, n.TrimEnd);
            if (p.TrimOffset != n.TrimOffset)
                _sink.SetF32(id, P.ShapeTrimOffset, n.TrimOffset);
            if (p.FillRule != n.FillRule)
                _sink.SetI32(id, P.ShapeFillRule, (int)n.FillRule);
        }

        private void SendShapePoints(uint id, Spread<Vector2> points)
        {
            int count = points.Count * 2;
            var buffer = FloatBuffer(count);
            for (int i = 0; i < count; i += 2)
            {
                var v = points[i / 2];
                buffer[i] = _mapping.ToQt(v.X);
                buffer[i + 1] = _mapping.ToQt(v.Y);
            }
            _sink.SetF32Array(id, P.ShapePoints, buffer.AsSpan(0, count));
        }

        private void SendShapePath(uint id, QtPath path)
        {
            var flat = path.Flatten();
            var verbs = flat.Verbs.AsSpan();
            var coordinates = flat.Points.AsSpan();
            var buffer = FloatBuffer(coordinates.Length);
            for (int i = 0; i < coordinates.Length; i++)
                buffer[i] = _mapping.ToQt(coordinates[i]);
            _sink.SetPath(id, P.ShapePath, verbs, buffer.AsSpan(0, coordinates.Length));
        }

        private void SendShapeDash(uint id, Spread<float> dash, float unit)
        {
            int count = dash.Count;
            var buffer = FloatBuffer(count);
            for (int i = 0; i < count; i++)
                buffer[i] = dash[i] / unit;
            _sink.SetF32Array(id, P.ShapeDash, buffer.AsSpan(0, count));
        }

        private float[] FloatBuffer(int length)
        {
            if (_floatBuffer.Length < length)
                _floatBuffer = new float[Math.Max(length, _floatBuffer.Length * 2)];
            return _floatBuffer;
        }

        /// <summary>Font size is always sent on creation: Qt's default font size is platform dependent.</summary>
        private void DiffText(uint id, bool created, Text p, Text n)
        {
            // The format is the element type (a change replaces the element, so it is only ever "created"): the native rich text
            // element starts as Html, which is sent anyway so that the element does not depend on its default.
            if (created && n.Format == TextFormat.Html)
                _sink.SetI32(id, P.TextFormat, (int)TextFormat.Html);
            // Runs replace the text until the next TEXT: the runs go out first, TEXT only without a chain, and (never in one frame
            // with SET_RICH_TEXT) also when the chain just went away, because the element then still shows the runs.
            if (n.RichText is not null)
                RichTextWriter.Runs(_sink, id, p.RichText, n.RichText);
            else if (p.RichText is not null || !string.Equals(p.Content, n.Content))
                _sink.SetString(id, P.Text, n.Content.AsSpan());
            if (!string.Equals(p.FontFamily, n.FontFamily))
                _sink.SetString(id, P.FontFamily, n.FontFamily.AsSpan());
            if (created || _rescale || _mapping.ToFontPixels(p.FontSize) != _mapping.ToFontPixels(n.FontSize))
                _sink.SetF32(id, P.FontSize, _mapping.ToFontPixels(n.FontSize));
            if (p.Weight != n.Weight)
                _sink.SetI32(id, P.FontWeight, n.Weight);
            if (p.Italic != n.Italic)
                _sink.SetBool(id, P.FontItalic, n.Italic);
            if (p.Color != n.Color)
                _sink.SetColor(id, P.Color, n.Color);
            if (p.HAlign != n.HAlign)
                _sink.SetI32(id, P.HorizontalAlignment, (int)n.HAlign);
            if (p.VAlign != n.VAlign)
                _sink.SetI32(id, P.VerticalAlignment, (int)n.VAlign);
            if (p.Wrap != n.Wrap)
                _sink.SetI32(id, P.WrapMode, (int)n.Wrap);
            if (p.Elide != n.Elide)
                _sink.SetI32(id, P.Elide, (int)n.Elide);
            if (p.LineHeight != n.LineHeight)
                _sink.SetF32(id, P.LineHeight, n.LineHeight);
            if (_rescale || p.LetterSpacing != n.LetterSpacing)
                _sink.SetF32(id, P.LetterSpacing, _mapping.ToQt(n.LetterSpacing));
            if (p.Autofit != n.Autofit)
                _sink.SetI32(id, P.FontSizeMode, (int)n.Autofit);
            // Style pin = slot 0 of the style table, after the pins: QtNative lays its set fields over them.
            var styles = new TextStyleWriter(_sink, id);
            styles.Slot(0, n.TextStyle, p.TextStyle, _mapping, _rescale);
            // Role slots (slot = TextRole) only exist on the rich text element; a replaced element has last sent = null.
            if (n.Format == TextFormat.Html && (_rescale || !ReferenceEquals(p.TextStyleSheet, n.TextStyleSheet)))
            {
                for (var role = TextRole.Strong; role <= TextRole.ListItem; role++)
                    styles.Slot((ushort)role, n.TextStyleSheet?[role], p.TextStyleSheet?[role], _mapping, _rescale);
            }
            // Span slots (from 13) of the chain; leaving the chain unsets them, so a later chain starts from nothing.
            RichTextWriter.Slots(ref styles, p.RichText, n.RichText, _mapping, _rescale);
            styles.End();
            if (p.RenderType != n.RenderType)
                _sink.SetI32(id, P.RenderType, (int)n.RenderType);
        }

        /// <summary>Button, RoundButton and ToolButton.</summary>
        private void DiffButton(uint id, ButtonBase p, ButtonBase n)
        {
            DiffTextEnabled(id, p.Text, n.Text, p.Enabled, n.Enabled);
            if (p.AutoRepeat != n.AutoRepeat)
                _sink.SetBool(id, P.AutoRepeat, n.AutoRepeat);
        }

        /// <summary>RadioButton: the checked state the node decided goes out as VALUE; QtNative does not toggle it on a click.</summary>
        private void DiffRadioButton(uint id, RadioButton p, RadioButton n)
        {
            DiffTextEnabled(id, p.Text, n.Text, p.Enabled, n.Enabled);
            if (p.Checked != n.Checked)
                _sink.SetBool(id, P.Value, n.Checked);
        }

        /// <summary>
        /// ItemDelegate, CheckDelegate, RadioDelegate, SwitchDelegate and SwipeDelegate: the same properties as the buttons plus the icon (the
        /// id of its QtImage, 0 = none, as at <see cref="DiffImage"/>), HIGHLIGHTED and the checked state. The value is only sent after a
        /// change (see <see cref="DiffToggle"/>); the one of Radio is the state the node decided. SwipeDelegate: the action labels, the
        /// behavior and the close counter.
        /// </summary>
        private void DiffDelegate(uint id, DelegateBase p, DelegateBase n)
        {
            DiffAutoSize(id, p.AutoSize, n.AutoSize);
            DiffTextEnabled(id, p.Text, n.Text, p.Enabled, n.Enabled);
            ulong pi = p.Icon?.Id ?? 0, ni = n.Icon?.Id ?? 0;
            if (pi != ni)
                _sink.SetU64(id, P.Image, ni);
            if (p.Highlighted != n.Highlighted)
                _sink.SetBool(id, P.Highlighted, n.Highlighted);
            switch (n)
            {
                case CheckDelegate c:
                    DiffDelegateValue(id, ((CheckDelegate)p).Value, c.Value);
                    break;
                case SwitchDelegate s:
                    DiffDelegateValue(id, ((SwitchDelegate)p).Value, s.Value);
                    break;
                case RadioDelegate r:
                    DiffDelegateValue(id, ((RadioDelegate)p).Checked, r.Checked);
                    break;
                case SwipeDelegate w:
                    var pw = (SwipeDelegate)p;
                    if (!string.Equals(pw.LeftAction, w.LeftAction))
                        _sink.SetString(id, P.LeftAction, w.LeftAction);
                    if (!string.Equals(pw.RightAction, w.RightAction))
                        _sink.SetString(id, P.RightAction, w.RightAction);
                    if (pw.Behavior != w.Behavior)
                        _sink.SetI32(id, P.SwipeBehavior, (int)w.Behavior);
                    if (pw.Close != w.Close)
                        _sink.SetI32(id, P.Close, w.Close);
                    break;
            }
        }

        private void DiffDelegateValue(uint id, bool previous, bool next)
        {
            if (previous != next)
                _sink.SetBool(id, P.Value, next);
        }

        private void DiffDelayButton(uint id, DelayButton p, DelayButton n)
        {
            DiffTextEnabled(id, p.Text, n.Text, p.Enabled, n.Enabled);
            if (p.Delay != n.Delay)
                _sink.SetF32(id, P.Delay, n.Delay);
        }

        private void DiffTextEnabled(uint id, string pText, string nText, bool pEnabled, bool nEnabled)
        {
            if (!string.Equals(pText, nText))
                _sink.SetString(id, P.Text, nText.AsSpan());
            if (pEnabled != nEnabled)
                _sink.SetBool(id, P.Enabled, nEnabled);
        }

        /// <summary>
        /// SpinBox: Minimum/Maximum before Value, otherwise Qt clamps the new value with the old bounds. Qt also
        /// clamps on every bound change, possibly against an intermediate range (new Minimum with old Maximum), so Value
        /// is resent whenever a bound changed; an equal SET VALUE is a no-op in Qt and sends no EVENT_VALUE.
        /// The diff is against the last sent description, also after a user change (EVENT_VALUE): the node then describes
        /// the user's value, the SET fixes a stale SET that Qt applied after the change.
        /// </summary>
        private void DiffSpinBox(uint id, SpinBox p, SpinBox n)
        {
            bool bounds = false;
            if (p.Minimum != n.Minimum)
            {
                _sink.SetI32(id, P.Minimum, n.Minimum);
                bounds = true;
            }
            if (p.Maximum != n.Maximum)
            {
                _sink.SetI32(id, P.Maximum, n.Maximum);
                bounds = true;
            }
            if (bounds || p.Value != n.Value)
                _sink.SetI32(id, P.Value, n.Value);
            if (p.Step != n.Step)
                _sink.SetI32(id, P.Step, n.Step);
            if (p.Editable != n.Editable)
                _sink.SetBool(id, P.Editable, n.Editable);
            if (p.Enabled != n.Enabled)
                _sink.SetBool(id, P.Enabled, n.Enabled);
        }

        /// <summary>CheckBox and Switch: the value is only sent after a change; see <see cref="DiffSpinBox"/> for the diff base.</summary>
        private void DiffToggle(uint id, bool pValue, bool nValue, bool pEnabled, bool nEnabled)
        {
            if (pValue != nValue)
                _sink.SetBool(id, P.Value, nValue);
            if (pEnabled != nEnabled)
                _sink.SetBool(id, P.Enabled, nEnabled);
        }

        /// <summary>Slider: Minimum/Maximum before Value and Value again after a bound change, like <see cref="DiffSpinBox"/>.</summary>
        private void DiffSlider(uint id, Slider p, Slider n)
        {
            if (DiffBounds(id, p.Minimum, n.Minimum, p.Maximum, n.Maximum) || p.Value != n.Value)
                _sink.SetF32(id, P.Value, n.Value);
            if (p.Step != n.Step)
                _sink.SetF32(id, P.Step, n.Step);
            if (p.Orientation != n.Orientation)
                _sink.SetI32(id, P.Orientation, (int)n.Orientation);
            if (p.Enabled != n.Enabled)
                _sink.SetBool(id, P.Enabled, n.Enabled);
        }

        /// <summary>Dial: like <see cref="DiffSlider"/>.</summary>
        private void DiffDial(uint id, Dial p, Dial n)
        {
            if (DiffBounds(id, p.Minimum, n.Minimum, p.Maximum, n.Maximum) || p.Value != n.Value)
                _sink.SetF32(id, P.Value, n.Value);
            if (p.Step != n.Step)
                _sink.SetF32(id, P.Step, n.Step);
            if (p.Wrap != n.Wrap)
                _sink.SetBool(id, P.Wrap, n.Wrap);
            if (p.InputMode != n.InputMode)
                _sink.SetI32(id, P.InputMode, (int)n.InputMode);
            if (p.Enabled != n.Enabled)
                _sink.SetBool(id, P.Enabled, n.Enabled);
        }

        /// <summary>RangeSlider: like <see cref="DiffSlider"/>; VALUE is the vec2 (From, To), so both handles move in one SET.</summary>
        private void DiffRangeSlider(uint id, RangeSlider p, RangeSlider n)
        {
            if (DiffBounds(id, p.Minimum, n.Minimum, p.Maximum, n.Maximum) || p.Value != n.Value)
                _sink.SetVec2(id, P.Value, n.Value.X, n.Value.Y);
            if (p.Step != n.Step)
                _sink.SetF32(id, P.Step, n.Step);
            if (p.Orientation != n.Orientation)
                _sink.SetI32(id, P.Orientation, (int)n.Orientation);
            if (p.Enabled != n.Enabled)
                _sink.SetBool(id, P.Enabled, n.Enabled);
        }

        /// <summary>Sends changed f32 bounds, Minimum first; returns true if one changed, so the caller resends VALUE.</summary>
        private bool DiffBounds(uint id, float pMinimum, float nMinimum, float pMaximum, float nMaximum)
        {
            bool bounds = false;
            if (pMinimum != nMinimum)
            {
                _sink.SetF32(id, P.Minimum, nMinimum);
                bounds = true;
            }
            if (pMaximum != nMaximum)
            {
                _sink.SetF32(id, P.Maximum, nMaximum);
                bounds = true;
            }
            return bounds;
        }

        /// <summary>
        /// ComboBox: ITEMS before VALUE, and VALUE again after ITEMS, because Qt resets the current index when the model
        /// changes. The items are compared by content, so a new spread with the same entries sends nothing.
        /// </summary>
        private void DiffComboBox(uint id, ComboBox p, ComboBox n)
        {
            if (DiffItems(id, p.Items, n.Items) || p.Index != n.Index)
                _sink.SetI32(id, P.Value, n.Index);
            if (p.Enabled != n.Enabled)
                _sink.SetBool(id, P.Enabled, n.Enabled);
        }

        /// <summary>Tumbler: like <see cref="DiffComboBox"/>.</summary>
        private void DiffTumbler(uint id, Tumbler p, Tumbler n)
        {
            if (DiffItems(id, p.Items, n.Items) || p.Index != n.Index)
                _sink.SetI32(id, P.Value, n.Index);
            if (p.VisibleItemCount != n.VisibleItemCount)
                _sink.SetI32(id, P.VisibleItemCount, n.VisibleItemCount);
            if (p.Wrap != n.Wrap)
                _sink.SetBool(id, P.Wrap, n.Wrap);
            if (p.Enabled != n.Enabled)
                _sink.SetBool(id, P.Enabled, n.Enabled);
        }

        /// <summary>ProgressBar: From/To (wire MINIMUM/MAXIMUM) before Value and Value again after a bound change, like <see cref="DiffSlider"/>.</summary>
        private void DiffProgressBar(uint id, ProgressBar p, ProgressBar n)
        {
            if (DiffBounds(id, p.From, n.From, p.To, n.To) || p.Value != n.Value)
                _sink.SetF32(id, P.Value, n.Value);
            if (p.Indeterminate != n.Indeterminate)
                _sink.SetBool(id, P.Indeterminate, n.Indeterminate);
            if (p.Enabled != n.Enabled)
                _sink.SetBool(id, P.Enabled, n.Enabled);
        }

        private void DiffBusyIndicator(uint id, BusyIndicator p, BusyIndicator n)
        {
            if (p.Running != n.Running)
                _sink.SetBool(id, P.Running, n.Running);
            if (p.Enabled != n.Enabled)
                _sink.SetBool(id, P.Enabled, n.Enabled);
        }

        /// <summary>PageIndicator: COUNT before VALUE, and VALUE again after COUNT, so the index is applied to the new dots.</summary>
        private void DiffPageIndicator(uint id, PageIndicator p, PageIndicator n)
        {
            bool count = p.Count != n.Count;
            if (count)
                _sink.SetI32(id, P.Count, n.Count);
            if (count || p.Index != n.Index)
                _sink.SetI32(id, P.Value, n.Index);
            if (p.Interactive != n.Interactive)
                _sink.SetBool(id, P.Interactive, n.Interactive);
            if (p.Enabled != n.Enabled)
                _sink.SetBool(id, P.Enabled, n.Enabled);
        }

        private void DiffEnabled(uint id, bool p, bool n)
        {
            if (p != n)
                _sink.SetBool(id, P.Enabled, n);
        }

        private void DiffSwipeView(uint id, SwipeView p, SwipeView n)
        {
            if (p.Interactive != n.Interactive)
                _sink.SetBool(id, P.Interactive, n.Interactive);
            if (p.Orientation != n.Orientation)
                _sink.SetI32(id, P.Orientation, (int)n.Orientation);
            DiffEnabled(id, p.Enabled, n.Enabled);
        }

        /// <summary>Drawer: EDGE and MODAL before VALUE, so an open in the same frame slides in from the new edge.</summary>
        private void DiffDrawer(uint id, Drawer p, Drawer n)
        {
            if (p.Edge != n.Edge)
                _sink.SetI32(id, P.Edge, (int)n.Edge);
            if (p.Modal != n.Modal)
                _sink.SetBool(id, P.Modal, n.Modal);
            if (p.Interactive != n.Interactive)
                _sink.SetBool(id, P.Interactive, n.Interactive);
            DiffEnabled(id, p.Enabled, n.Enabled);
            if (p.Open != n.Open)
                _sink.SetBool(id, P.Value, n.Open);
        }

        /// <summary>Popup: MODAL and CLOSE_POLICY before VALUE, so an open in the same frame already has them.</summary>
        private void DiffPopup(uint id, Popup p, Popup n)
        {
            if (p.Modal != n.Modal)
                _sink.SetBool(id, P.Modal, n.Modal);
            if (p.ClosePolicy != n.ClosePolicy)
                _sink.SetI32(id, P.ClosePolicy, ToQtClosePolicy(n.ClosePolicy));
            DiffEnabled(id, p.Enabled, n.Enabled);
            if (p.Open != n.Open)
                _sink.SetBool(id, P.Value, n.Open);
        }

        /// <summary>Dialog: everything before VALUE, so an open in the same frame shows the new title and buttons.</summary>
        private void DiffDialog(uint id, Dialog p, Dialog n)
        {
            if (p.Title != n.Title)
                _sink.SetString(id, P.Title, n.Title);
            if (p.StandardButtons != n.StandardButtons)
                _sink.SetI32(id, P.StandardButtons, (int)n.StandardButtons);
            if (p.Modal != n.Modal)
                _sink.SetBool(id, P.Modal, n.Modal);
            if (p.ClosePolicy != n.ClosePolicy)
                _sink.SetI32(id, P.ClosePolicy, ToQtClosePolicy(n.ClosePolicy));
            DiffEnabled(id, p.Enabled, n.Enabled);
            if (p.Open != n.Open)
                _sink.SetBool(id, P.Value, n.Open);
        }

        /// <summary>Menu: TITLE and CLOSE_POLICY before VALUE, so an open in the same frame already has them.</summary>
        private void DiffMenu(uint id, Menu p, Menu n)
        {
            if (!string.Equals(p.Title, n.Title))
                _sink.SetString(id, P.Title, n.Title);
            if (p.ClosePolicy != n.ClosePolicy)
                _sink.SetI32(id, P.ClosePolicy, ToQtClosePolicy(n.ClosePolicy));
            DiffEnabled(id, p.Enabled, n.Enabled);
            if (p.Open != n.Open)
                _sink.SetBool(id, P.Value, n.Open);
        }

        /// <summary>System dialogs: everything before VALUE, so an open in the same frame already has the new settings.</summary>
        private void DiffSystemDialog(uint id, bool created, SystemDialog p, SystemDialog n)
        {
            if (!string.Equals(p.Title, n.Title))
                _sink.SetString(id, P.Title, n.Title);
            switch (n)
            {
                case FileDialog nf:
                    var pf = (FileDialog)p;
                    if (pf.FileMode != nf.FileMode)
                        _sink.SetI32(id, P.FileMode, (int)nf.FileMode);
                    DiffStringList(id, P.NameFilters, pf.NameFilters, nf.NameFilters);
                    if (!string.Equals(pf.CurrentFolder, nf.CurrentFolder))
                        _sink.SetString(id, P.CurrentFolder, nf.CurrentFolder);
                    if (!string.Equals(pf.SelectedFile, nf.SelectedFile))
                        _sink.SetString(id, P.SelectedFile, nf.SelectedFile);
                    break;
                case FolderDialog nd:
                    if (!string.Equals(((FolderDialog)p).CurrentFolder, nd.CurrentFolder))
                        _sink.SetString(id, P.CurrentFolder, nd.CurrentFolder);
                    break;
                case ColorDialog nc:
                    var pc = (ColorDialog)p;
                    if (pc.Color != nc.Color)
                        _sink.SetColor(id, P.Color, nc.Color);
                    if (pc.ShowAlpha != nc.ShowAlpha)
                        _sink.SetBool(id, P.ShowAlpha, nc.ShowAlpha);
                    break;
                case FontDialog nt:
                    var pt = ((FontDialog)p).Font;
                    var font = nt.Font;
                    if (!string.Equals(pt.Family, font.Family))
                        _sink.SetString(id, P.FontFamily, font.Family);
                    // Like Text: the size is in pixels of the current mapping, so it goes again on create and on a rescale.
                    if (created || _rescale || _mapping.ToFontPixels(pt.Size) != _mapping.ToFontPixels(font.Size))
                        _sink.SetF32(id, P.FontSize, _mapping.ToFontPixels(font.Size));
                    if (pt.Weight != font.Weight)
                        _sink.SetI32(id, P.FontWeight, font.Weight);
                    if (pt.Italic != font.Italic)
                        _sink.SetBool(id, P.FontItalic, font.Italic);
                    break;
                case MessageDialog nm:
                    var pm = (MessageDialog)p;
                    if (!string.Equals(pm.Text, nm.Text))
                        _sink.SetString(id, P.Text, nm.Text);
                    if (!string.Equals(pm.InformativeText, nm.InformativeText))
                        _sink.SetString(id, P.InformativeText, nm.InformativeText);
                    if (!string.Equals(pm.DetailedText, nm.DetailedText))
                        _sink.SetString(id, P.DetailedText, nm.DetailedText);
                    if (pm.StandardButtons != nm.StandardButtons)
                        _sink.SetI32(id, P.StandardButtons, (int)nm.StandardButtons);
                    break;
            }
            if (p.Open != n.Open)
                _sink.SetBool(id, P.Value, n.Open);
        }

        /// <summary>MenuItem: CHECKABLE before VALUE, so Qt keeps a checked state set in the same frame.</summary>
        private void DiffMenuItem(uint id, MenuItem p, MenuItem n)
        {
            DiffTextEnabled(id, p.Text, n.Text, p.Enabled, n.Enabled);
            if (p.Checkable != n.Checkable)
                _sink.SetBool(id, P.Checkable, n.Checkable);
            if (p.Checked != n.Checked)
                _sink.SetBool(id, P.Value, n.Checked);
        }

        // Qt's Popup.CloseOnEscape and Popup.CloseOnPressOutside.
        private const int qtCloseOnEscape = 0x10;
        private const int qtCloseOnPressOutside = 0x01;

        /// <summary>CLOSE_POLICY: <see cref="ClosePolicy"/> in Qt's closePolicy bits.</summary>
        internal static int ToQtClosePolicy(ClosePolicy policy)
            => ((policy & ClosePolicy.Escape) != 0 ? qtCloseOnEscape : 0) | ((policy & ClosePolicy.ClickOutside) != 0 ? qtCloseOnPressOutside : 0);

        /// <summary>ListView: ROW_HEIGHT, then what both item views have (<see cref="DiffItemView"/>).</summary>
        private void DiffListView(uint id, bool created, ListView p, ListView n)
        {
            if (created || _rescale || p.RowHeight != n.RowHeight)
                _sink.SetF32(id, P.RowHeight, _mapping.ToQt(n.RowHeight));
            DiffItemView(id, created, p, n);
        }

        /// <summary>GridView: CELL_SIZE, FLOW, then what both item views have (<see cref="DiffItemView"/>).</summary>
        private void DiffGridView(uint id, bool created, GridView p, GridView n)
        {
            if (created || _rescale || p.CellSize != n.CellSize)
                _sink.SetVec2(id, P.CellSize, _mapping.ToQt(n.CellSize.X), _mapping.ToQt(n.CellSize.Y));
            if (created ? n.Flow != FlowDirection.LeftToRight : p.Flow != n.Flow)
                _sink.SetI32(id, P.Flow, (int)n.Flow);
            DiffItemView(id, created, p, n);
        }

        /// <summary>TreeView: ROW_HEIGHT, INDENTATION, then what all item views have (<see cref="DiffItemView"/>), then EXPANDED, which
        /// refers to the rows after the edits.</summary>
        private void DiffTreeView(uint id, bool created, TreeView p, TreeView n)
        {
            if (created || _rescale || p.RowHeight != n.RowHeight)
                _sink.SetF32(id, P.RowHeight, _mapping.ToQt(n.RowHeight));
            if (created || _rescale || p.Indentation != n.Indentation)
                _sink.SetF32(id, P.Indentation, Math.Max(0f, _mapping.ToQt(n.Indentation)));
            DiffItemView(id, created, p, n);
            if (created ? n.Expanded.Count > 0 : !SpreadEquality.SameContent(p.Expanded, n.Expanded))
                _sink.SetI32List(id, P.Expanded, n.Expanded.AsSpan());
        }

        /// <summary>
        /// TableView: VIEW_LINK, COLUMN_COUNT, COLUMN_WIDTHS (one per column, the missing ones at the default width), ROW_HEIGHT, then
        /// what all item views have (<see cref="DiffItemView"/>) and the current column.
        /// </summary>
        private void DiffTableView(uint id, bool created, TableView p, TableView n)
        {
            if (created ? n.LinkKey != 0 : p.LinkKey != n.LinkKey)
                _sink.SetI32(id, P.ViewLink, n.LinkKey);
            if (created ? n.ColumnCount != 0 : p.ColumnCount != n.ColumnCount)
                _sink.SetI32(id, P.ColumnCount, n.ColumnCount);
            if (created ? n.ColumnCount > 0 : _rescale || p.ColumnCount != n.ColumnCount || !SpreadEquality.SameContent(p.ColumnWidths, n.ColumnWidths))
            {
                var widths = n.ColumnWidths.AsSpan();
                var buffer = FloatBuffer(n.ColumnCount);
                for (int i = 0; i < n.ColumnCount; i++)
                    buffer[i] = i < widths.Length && widths[i] > 0 ? _mapping.ToQt(widths[i]) : _mapping.ToQt(TableView.DefaultColumnWidth);
                _sink.SetF32Array(id, P.ColumnWidths, buffer.AsSpan(0, n.ColumnCount));
            }
            if (created || _rescale || p.RowHeight != n.RowHeight)
                _sink.SetF32(id, P.RowHeight, _mapping.ToQt(Math.Max(n.RowHeight, 1e-3f)));
            DiffItemView(id, created, p, n);
            if (created ? n.CurrentColumn != -1 : p.CurrentColumn != n.CurrentColumn)
                _sink.SetI32(id, P.CurrentColumn, n.CurrentColumn);
        }

        /// <summary>HorizontalHeaderView and VerticalHeaderView: VIEW_LINK, COLUMN_COUNT (the sections) and HEADER_TITLES.</summary>
        private void DiffHeaderView(uint id, bool created, HeaderView p, HeaderView n)
        {
            if (created ? n.LinkKey != 0 : p.LinkKey != n.LinkKey)
                _sink.SetI32(id, P.ViewLink, n.LinkKey);
            if (created ? n.Count != 0 : p.Count != n.Count)
                _sink.SetI32(id, P.ColumnCount, n.Count);
            if (created ? n.Titles.Count > 0 : !SpreadEquality.SameContent(p.Titles, n.Titles))
                _sink.SetStringList(id, P.HeaderTitles, n.Titles.AsSpan());
        }

        /// <summary>
        /// ListView, GridView, TableView and TreeView: SELECTION_MODE, SET_MODEL when the model changed (the node's edits if this mirror saw the
        /// version before, else a reset to the row count: a new element, or a frame the reconciler did not see; a TreeView adds the depths
        /// of the rows they bring), then the current row and the selection, which refer to the rows after the edits.
        /// </summary>
        private void DiffItemView(uint id, bool created, ItemView p, ItemView n)
        {
            if (created ? n.SelectionMode != SelectionMode.Single : p.SelectionMode != n.SelectionMode)
                _sink.SetI32(id, P.SelectionMode, (int)n.SelectionMode);
            var tree = n as TreeView;
            if (!created && n.ModelVersion == p.ModelVersion + 1)
            {
                _sink.SetModel(id, n.ModelEdits.AsSpan(), tree is null ? default : tree.ModelDepths.AsSpan());
            }
            else if (created || p.ModelVersion != n.ModelVersion)
            {
                var reset = ModelEdit.Reset(n.RowCount);
                _sink.SetModel(id, new ReadOnlySpan<ModelEdit>(in reset), tree is null ? default : tree.Depths.AsSpan());
            }
            if (created ? n.CurrentIndex != -1 : p.CurrentIndex != n.CurrentIndex)
                _sink.SetI32(id, P.Value, n.CurrentIndex);
            if (created ? n.Selection.Count > 0 : !SpreadEquality.SameContent(p.Selection, n.Selection))
                _sink.SetI32List(id, P.Selection, n.Selection.AsSpan());
        }

        /// <summary>Frame, Pane, GroupBox, Page, ScrollView: PADDING in logical pixels, -1 when unset (the style's).</summary>
        private void DiffPadding(uint id, Optional<float> p, Optional<float> n)
        {
            if ((_rescale && n.HasValue) || !p.Equals(n))
                _sink.SetF32(id, P.Padding, n.HasValue ? Math.Max(0f, _mapping.ToQt(n.Value)) : -1f);
        }

        private void DiffScrollView(uint id, ScrollView p, ScrollView n)
        {
            if (p.HorizontalScrollBar != n.HorizontalScrollBar)
                _sink.SetI32(id, P.HorizontalScrollBar, (int)n.HorizontalScrollBar);
            if (p.VerticalScrollBar != n.VerticalScrollBar)
                _sink.SetI32(id, P.VerticalScrollBar, (int)n.VerticalScrollBar);
            if (p.ScrollBarKind != n.ScrollBarKind)
                _sink.SetI32(id, P.ScrollBarKind, (int)n.ScrollBarKind);
            DiffPadding(id, p.Padding, n.Padding);
            DiffEnabled(id, p.Enabled, n.Enabled);
        }

        /// <summary>
        /// The properties that refer to the children, once they are reconciled, so they always refer to what QtNative holds. Called by
        /// the reconciler after the children (<see cref="Write"/> runs before them); other types send nothing.
        /// <list type="bullet">
        /// <item>TabBar, SwipeView, StackView: VALUE (the current index) when it changed and again when the number of children changed.</item>
        /// <item>Page: HEADER and FOOTER (indices among the children) when they changed.</item>
        /// <item>ScrollView: VALUE (the scroll position) when it changed, so QtNative keeps it inside the content just placed.</item>
        /// <item>SplitView: SIZES when they changed and again when the number of children changed.</item>
        /// <item>ListView, GridView: SLOT_ROWS when they changed; TableView: SLOT_COLUMNS and SLOT_ROWS.</item>
        /// </list>
        /// </summary>
        public void WriteAfterChildren(uint id, Element? previous, Element next, in SpaceMapping mapping, bool rescale)
        {
            var prev = previous ?? DefaultOf(next.Type);
            switch (next)
            {
                case Page n:
                    var p = (Page)prev;
                    if (p.HeaderIndex != n.HeaderIndex)
                        _sink.SetI32(id, P.Header, n.HeaderIndex);
                    if (p.FooterIndex != n.FooterIndex)
                        _sink.SetI32(id, P.Footer, n.FooterIndex);
                    return;
                case ScrollView n:
                    var position = ((ScrollView)prev).ScrollPosition;
                    if ((rescale && n.ScrollPosition != Vector2.Zero) || position != n.ScrollPosition)
                        _sink.SetVec2(id, P.Value, mapping.ToQt(n.ScrollPosition.X), mapping.ToQt(n.ScrollPosition.Y));
                    return;
                case SplitView n:
                    WriteSizes(id, (SplitView)prev, n, mapping, rescale);
                    return;
                case TableView n:
                    if (!((TableView)prev).SlotColumns.AsSpan().SequenceEqual(n.SlotColumns.AsSpan()))
                        _sink.SetI32List(id, P.SlotColumns, n.SlotColumns.AsSpan());
                    if (!((TableView)prev).SlotRows.AsSpan().SequenceEqual(n.SlotRows.AsSpan()))
                        _sink.SetI32List(id, P.SlotRows, n.SlotRows.AsSpan());
                    return;
                case ItemView n:
                    if (!((ItemView)prev).SlotRows.AsSpan().SequenceEqual(n.SlotRows.AsSpan()))
                        _sink.SetI32List(id, P.SlotRows, n.SlotRows.AsSpan());
                    return;
            }
            if (!TryGetIndex(next, out int index))
                return;
            TryGetIndex(prev, out int old);
            if (index != old || prev.ChildItems.Length != next.ChildItems.Length)
                _sink.SetI32(id, P.Value, index);
        }

        /// <summary>SplitView: SIZES in logical pixels (one per entry of Sizes; QtNative matches them to the panes).</summary>
        private void WriteSizes(uint id, SplitView p, SplitView n, in SpaceMapping mapping, bool rescale)
        {
            var sizes = n.Sizes.AsSpan();
            bool changed = !ReferenceEquals(p.Sizes, n.Sizes) && !p.Sizes.AsSpan().SequenceEqual(sizes);
            if (!changed && !(rescale && sizes.Length > 0) && (sizes.Length == 0 || p.ChildItems.Length == n.ChildItems.Length))
                return;
            var buffer = FloatBuffer(sizes.Length);
            for (int i = 0; i < sizes.Length; i++)
                buffer[i] = sizes[i] > 0 ? mapping.ToQt(sizes[i]) : 0f;
            _sink.SetF32Array(id, P.Sizes, buffer.AsSpan(0, sizes.Length));
        }

        private static bool TryGetIndex(Element element, out int index)
        {
            switch (element)
            {
                case TabBar t: index = t.Index; return true;
                case SwipeView s: index = s.Index; return true;
                case StackView s: index = s.Index; return true;
                default: index = 0; return false;
            }
        }

        /// <summary>Sends ITEMS if the entries differ; returns true if it did.</summary>
        private bool DiffItems(uint id, Spread<string> p, Spread<string> n) => DiffStringList(id, P.Items, p, n);

        /// <summary>Sends the string list <paramref name="prop"/> if the entries differ; returns true if it did.</summary>
        private bool DiffStringList(uint id, ushort prop, Spread<string> p, Spread<string> n)
        {
            if (ReferenceEquals(p, n) || p.AsSpan().SequenceEqual(n.AsSpan()))
                return false;
            _sink.SetStringList(id, prop, n.AsSpan());
            return true;
        }

        private void DiffTextArea(uint id, TextArea p, TextArea n)
        {
            if (!string.Equals(p.Value, n.Value))
                _sink.SetString(id, P.Value, n.Value);
            if (!string.Equals(p.Placeholder, n.Placeholder))
                _sink.SetString(id, P.Placeholder, n.Placeholder);
            if (p.Wrap != n.Wrap)
                _sink.SetBool(id, P.Wrap, n.Wrap);
            if (p.Editable != n.Editable)
                _sink.SetBool(id, P.Editable, n.Editable);
            if (p.Enabled != n.Enabled)
                _sink.SetBool(id, P.Enabled, n.Enabled);
        }

        private void DiffTextField(uint id, TextField p, TextField n)
        {
            if (!string.Equals(p.Value, n.Value))
                _sink.SetString(id, P.Value, n.Value);
            if (!string.Equals(p.Placeholder, n.Placeholder))
                _sink.SetString(id, P.Placeholder, n.Placeholder);
            if (p.Editable != n.Editable)
                _sink.SetBool(id, P.Editable, n.Editable);
            if (p.Enabled != n.Enabled)
                _sink.SetBool(id, P.Enabled, n.Enabled);
        }

        /// <summary>
        /// Image: the resource id of the QtImage, 0 = none. Sent when the id changes; a QtImage whose content is
        /// replaced in place (ToQtImage) keeps its id, QtNative swaps the texture itself.
        /// </summary>
        private void DiffImage(uint id, Image p, Image n)
        {
            ulong pi = p.Source?.Id ?? 0, ni = n.Source?.Id ?? 0;
            if (pi != ni)
                _sink.SetU64(id, P.Image, ni);
            if (p.FillMode != n.FillMode)
                _sink.SetI32(id, P.FillMode, (int)n.FillMode);
            if (p.Smooth != n.Smooth)
                _sink.SetBool(id, P.Smooth, n.Smooth);
        }

        /// <summary>
        /// Video: Rate is clamped to &gt;= <see cref="Video.MinRate"/> and Volume to 0..1 here (QtNative rejects other
        /// values with -7), so a patch can animate them freely. Values equal after clamping are not resent.
        /// </summary>
        private void DiffVideo(uint id, Video p, Video n)
        {
            string pp = p.Path?.Value ?? string.Empty;
            string np = n.Path?.Value ?? string.Empty;
            if (!string.Equals(pp, np))
                _sink.SetString(id, P.Source, np.AsSpan());
            if (p.FillMode != n.FillMode)
                _sink.SetI32(id, P.FillMode, (int)n.FillMode);
            if (p.Loop != n.Loop)
                _sink.SetBool(id, P.Loop, n.Loop);
            if (p.KeepLastFrame != n.KeepLastFrame)
                _sink.SetBool(id, P.KeepLastFrame, n.KeepLastFrame);
            float pr = Video.ClampRate(p.Rate), nr = Video.ClampRate(n.Rate);
            if (pr != nr)
                _sink.SetF32(id, P.PlaybackRate, nr);
            float pv = Video.ClampVolume(p.Volume), nv = Video.ClampVolume(n.Volume);
            if (pv != nv)
                _sink.SetF32(id, P.Volume, nv);
            // Before Playing, so Qt's output is off before the first buffer plays; Video [VL.Qt] keeps 0 and never sends it.
            if (p.AudioTap != n.AudioTap)
                _sink.SetU64(id, P.AudioTap, n.AudioTap);
            // Last: QtNative starts playback when Playing arrives (or once the media is loaded).
            if (p.Playing != n.Playing)
                _sink.SetBool(id, P.Playing, n.Playing);
        }

        /// <summary>
        /// Auto Size (containers and Button): QtNative applies the implicit size while on and the last Size while off,
        /// so only the flag is sent here; Size is not resent when it flips.
        /// </summary>
        private void DiffAutoSize(uint id, bool p, bool n)
        {
            if (p != n)
                _sink.SetBool(id, P.AutoSize, n);
        }

        private void DiffLayout(uint id, float pSpacing, float nSpacing, float pPadding, float nPadding, int pAlign, int nAlign)
        {
            if (_rescale || pSpacing != nSpacing)
                _sink.SetF32(id, P.Spacing, _mapping.ToQt(nSpacing));
            if (_rescale || pPadding != nPadding)
                _sink.SetF32(id, P.Padding, _mapping.ToQt(nPadding));
            if (pAlign != nAlign)
                _sink.SetI32(id, P.ChildAlignment, nAlign);
        }

        /// <summary>Grid: counts and direction as they are, Spacing as vec2 (column gap, row gap), the cell alignment as Qt::AlignmentFlag.</summary>
        private void DiffGrid(uint id, Grid p, Grid n)
        {
            if (p.Columns != n.Columns)
                _sink.SetI32(id, P.Columns, n.Columns);
            if (p.Rows != n.Rows)
                _sink.SetI32(id, P.Rows, n.Rows);
            if (p.Direction != n.Direction)
                _sink.SetI32(id, P.FlowDirection, (int)n.Direction);
            if (_rescale || p.Spacing != n.Spacing)
                _sink.SetVec2(id, P.Spacing, _mapping.ToQt(n.Spacing.X), _mapping.ToQt(n.Spacing.Y));
            if (_rescale || p.Padding != n.Padding)
                _sink.SetF32(id, P.Padding, _mapping.ToQt(n.Padding));
            DiffItemAlignment(id, (int)p.HorizontalAlignment, (int)n.HorizontalAlignment, (int)p.VerticalAlignment, (int)n.VerticalAlignment);
        }

        /// <summary>Flow: direction, Spacing (f32, both axes), Padding, the line alignment as Qt::AlignmentFlag.</summary>
        private void DiffFlow(uint id, Flow p, Flow n)
        {
            if (p.Direction != n.Direction)
                _sink.SetI32(id, P.FlowDirection, (int)n.Direction);
            if (_rescale || p.Spacing != n.Spacing)
                _sink.SetF32(id, P.Spacing, _mapping.ToQt(n.Spacing));
            if (_rescale || p.Padding != n.Padding)
                _sink.SetF32(id, P.Padding, _mapping.ToQt(n.Padding));
            DiffItemAlignment(id, (int)p.HorizontalAlignment, (int)n.HorizontalAlignment, (int)p.VerticalAlignment, (int)n.VerticalAlignment);
        }

        private void DiffItemAlignment(uint id, int pH, int nH, int pV, int nV)
        {
            if (pH != nH)
                _sink.SetI32(id, P.HorizontalAlignment, nH);
            if (pV != nV)
                _sink.SetI32(id, P.VerticalAlignment, nV);
        }

        /// <summary>
        /// Shader: shader resource ids (0 = none), Blending, MeshResolution (clamped to &gt;= 1, QtNative rejects
        /// smaller values with -7). Source and the uniforms follow in <see cref="WriteShader"/>.
        /// </summary>
        private void DiffShader(uint id, Shader p, Shader n)
        {
            if (p.FragmentShaderId != n.FragmentShaderId)
                _sink.SetU64(id, P.FragmentShader, n.FragmentShaderId);
            if (p.VertexShaderId != n.VertexShaderId)
                _sink.SetU64(id, P.VertexShader, n.VertexShaderId);
            if (p.Blending != n.Blending)
                _sink.SetBool(id, P.Blending, n.Blending);
            int px = Math.Max(1, p.MeshResolution.X), py = Math.Max(1, p.MeshResolution.Y);
            int nx = Math.Max(1, n.MeshResolution.X), ny = Math.Max(1, n.MeshResolution.Y);
            if (px != nx || py != ny)
                _sink.SetIvec2(id, P.MeshResolution, nx, ny);
        }

        /// <summary>
        /// Shader, after the children of <paramref name="item"/> were reconciled (their ids are final): SET Source ref(input id)
        /// whenever the input child object changed (0 = none), then the uniforms (texture uniforms need the ids of their children).
        /// </summary>
        public void WriteShader(ItemMirror item, Shader next)
        {
            var shader = item.Shader ??= new ShaderMirror();
            var kids = item.Children;
            // Input is the first child (Shader.ChildItems), texture elements follow.
            ItemMirror? source = next.Input is not null && kids.Count > 0 ? kids[0] : null;
            if (!ReferenceEquals(source, shader.Source))
            {
                shader.Source = source;
                _sink.SetRef(item.Id, P.Source, source?.Id ?? IdAllocator.Root);
            }
            UniformWriter.Write(_sink, item.Id, shader, next, kids);
        }

        /// <summary>Exact component-wise equality (any change, however small, is sent).</summary>
        private static bool Same(in Matrix a, in Matrix b) =>
            a.M11 == b.M11 && a.M12 == b.M12 && a.M13 == b.M13 && a.M14 == b.M14 &&
            a.M21 == b.M21 && a.M22 == b.M22 && a.M23 == b.M23 && a.M24 == b.M24 &&
            a.M31 == b.M31 && a.M32 == b.M32 && a.M33 == b.M33 && a.M34 == b.M34 &&
            a.M41 == b.M41 && a.M42 == b.M42 && a.M43 == b.M43 && a.M44 == b.M44;
    }
}
