/*
 * protocol.h - single source of truth for the VL.Qt command buffer protocol: the wire format only.
 * What the commands, events and values mean (ordering, defaults, error behaviour): docs/contributing/protocol.md.
 *
 * Mirrored 1:1 in src/VL.Qt/Wire/Protocol.cs. The unit test ProtocolDriftTests parses this file
 * and compares every constant (name + value) with Protocol.cs, so keep the format simple:
 *   - only `#define VLQT_<NAME> <integer>` and `enum { VLQT_<GROUP>_<NAME> = <integer>, ... };`
 *   - one constant per line, explicit values, no expressions.
 * Naming rule for the mirror: VLQT_<GROUP>_<UPPER_SNAKE> <-> Protocol.<Group>.<PascalCase>
 * (e.g. VLQT_OP_SET_CLEAR_COLOR <-> Protocol.Op.SetClearColor); plain #defines map to Protocol.<PascalCase>. A group
 * name of the mirror that ends in Id or Flags drops that word in C (Protocol.EventId.Hover <-> VLQT_EVENT_HOVER,
 * Protocol.ImageLoadFlags.Mipmaps <-> VLQT_IMAGE_LOAD_MIPMAPS).
 *
 * Wire format (little-endian, every command 4-byte aligned):
 *   header  u16 op, u16 flags (0, reserved), u32 payloadLen (payload bytes after the header, excluding alignment padding;
 *           at most VLQT_MAX_COMMAND_PAYLOAD)
 *   CREATE      u32 id, u16 type
 *   DESTROY     u32 id
 *   REPARENT    u32 id, u32 parent, u32 index (parent 0 = window root)
 *   SET         u32 id, u16 prop, u16 valueType, value
 *   BIND        u32 id, u32 feedbackId (feedbackId 0 = unbind)
 *   SET_CLEAR_COLOR color
 *   RESET       (no payload)
 *   SET_CLEAR   u32 clear
 *   SET_SPACE   u32 space (vlqt_space)
 *   SET_STYLE   u32 id, u16 count, u16 flags (vlqt_style_set), then count entries, each 4-byte aligned:
 *               u16 field (vlqt_style_field), u8 state (vlqt_style_state), u8 valueType, value (like SET; color or f32).
 *               The text of a widget is not part of it: it goes as SET_TEXT_STYLES, one slot per state.
 *   SET_UNIFORMS u32 id, u16 count, u16 flags (vlqt_uniform_set), then count entries, each 4-byte aligned:
 *               u16 valueType, u16 nameLen (1..VLQT_UNIFORM_NAME_MAX), name (UTF-8, no terminator), padding to 4,
 *               value (like SET, or a list for a uniform array), padding to 4
 *   SET_EFFECT_CHAIN u32 id, u16 linkCount, u16 flags (0, reserved), then linkCount links in application order, each
 *               u16 kind (vlqt_effect_chain_link), u16 count, u32 bodyLen, body (bodyLen bytes, 4-byte aligned)
 *     kind MULTI: count entries, each u16 key (vlqt_multi_effect_key), u16 valueType, value like SET, padding to 4
 *     kind SHADER: u16 template (vlqt_effect_template), u16 shaderCount, u64 shaderIds[shaderCount], 4 x f32 padding
 *               (left, top, right, bottom), f32 strength, then count uniform entries like SET_UNIFORMS (lists included)
 *   SET_QML_PROPERTIES u32 id, u16 count, u16 flags (0, reserved), then count entries like SET_UNIFORMS entries
 *               (u16 valueType, u16 nameLen, name, padding to 4, value, padding to 4); STRING, LIST, DATE_TIME and FONT are allowed
 *   SET_TEXT_STYLES u32 id, u16 count, u16 flags (vlqt_text_style_set), then count entries, each 4-byte aligned:
 *               u16 slot, u16 field (vlqt_text_style_field), u8 valueType, 3 x u8 0 (VLQT_TEXT_STYLE_ENTRY_HEADER_SIZE bytes),
 *               value, padding to 4. The style table of an element; the slot meaning depends on the element: TEXT and
 *               RICH_TEXT use slot 0 for the Style pin; RICH_TEXT uses slot = vlqt_text_role (1..12) for the role styles and
 *               keeps higher slots for spans, TEXT ignores slots above 0; a styled widget (Controls) uses
 *               slot = vlqt_style_state, each slot the complete text style of that state (the sender lays Normal under the
 *               other states, QtNative does no fallback between slots) with font size in logical pixels. valueType is the
 *               one type of the field (comment at vlqt_text_style_field) or
 *               VLQT_TEXT_STYLE_UNSET: the field becomes unset (inherited) and no value follows. A field not named keeps
 *               its value; a slot is created by its first entry. Axes and features are tag lists:
 *               TAG_F32_LIST u32 count, count x (u32 tag, f32 value); TAG_U32_LIST u32 count, count x (u32 tag, u32 value);
 *               count at most VLQT_LIST_VALUE_MAX_COUNT, tag = OpenType tag packed big-endian ('w'<<24|'g'<<16|'h'<<8|'t',
 *               QFont::Tag::value()); a later duplicate tag wins. An empty list is a set value (no axes), unlike UNSET.
 *   SET_MODEL   u32 id, u32 editCount (VLQT_SET_MODEL_FIELDS_SIZE bytes), then editCount edits of VLQT_MODEL_EDIT_SIZE bytes:
 *               u32 kind (vlqt_model_edit), i32 a, i32 b, i32 c. The edits of an item view's row model in order, each on the
 *               rows the edits before it left: RESET (a = row count), INSERT (a = at, b = count), REMOVE (a = at, b = count),
 *               MOVE (a = from, b = to: the first moved row's index after the move, c = count); unused fields 0. TREE_VIEW only:
 *               then u32 depthCount and depthCount x i32, the depths of the rows that RESET and INSERT bring, in the order of the
 *               edits (a RESET brings all its rows); without it the command ends after the edits (ListView, GridView).
 *   SET_RICH_TEXT u32 id, u32 runCount (VLQT_RICH_TEXT_FIELDS_SIZE bytes), then runCount runs, each 4-byte aligned:
 *               u16 kind (vlqt_rich_text_run), u16 slot, u16 role (0 or vlqt_text_role), u16 0
 *               (VLQT_RICH_TEXT_RUN_HEADER_SIZE bytes), u32 textLen, text (UTF-8), padding to 4, u32 linkLen, link (UTF-8),
 *               padding to 4. slot = 0 (no style of its own) or a slot of SET_TEXT_STYLES from
 *               VLQT_TEXT_STYLE_FIRST_SPAN_SLOT on. RICH_TEXT only; the whole run list of the element.
 * Values: f32, i32, bool (u8), color (4 x f32, straight alpha), rectf (4 x f32: x, y, w, h),
 *         mat4 (16 x f32, row-major like Stride), string (u32 len + UTF-8), ref (u32 id), u64,
 *         vec2/vec3/vec4 (2/3/4 x f32), ivec2 (2 x i32), sampler (8 bytes: u8 filter, u8 mip filter, u8 address U,
 *         u8 address V, 4 reserved bytes),
 *         f32 array (u32 count, count x f32), path (u32 verbCount, u32 pointCount, verbCount x u8, zero padding to 4 bytes,
 *         pointCount x 2 x f32; verbs: vlqt_path_verb),
 *         list (SET_QML_PROPERTIES, EVENT_QML_PROPERTY, EVENT_QML_SIGNAL, uniform arrays in SET_UNIFORMS and SHADER links,
 *         SET ITEMS and NAME_FILTERS with elemType STRING only, and SET SLOT_ROWS, SELECTION and EXPANDED with elemType I32 only):
 *         u16 elemType, u16 0 (reserved), u32 count (0..VLQT_LIST_VALUE_MAX_COUNT), then count elements of elemType.
 *         QML elemType is F32, I32, BOOL, STRING, COLOR, RECTF, VEC2, VEC3, VEC4 or DATE_TIME (never LIST or FONT); uniform
 *         elemType is F32, I32, BOOL, VEC2, VEC3, VEC4, COLOR or MAT4 (MAT4 only in uniforms). A fixed-size element is
 *         encoded like its value type, without padding between the elements (BOOL: count x u8); a STRING element is u32 len
 *         + UTF-8 + zero padding to 4, the last one too. The list ends after its last element; the entry or argument around it pads it to 4 like any value.
 *         datetime (QML values only, like list): i64 milliseconds since 1970-01-01 UTC; INT64_MIN = no date (an invalid QDateTime).
 *         font (QML values only, like list): f32 pixel size, i32 weight (1..1000), u8 italic, 3 x u8 0 (reserved), u32 familyLen,
 *         family UTF-8 (empty = the default family of the app); VLQT_FONT_VALUE_HEADER_SIZE bytes in front of the family.
 * Ids are u32, assigned by the C# reconciler; 0 = window root.
 *
 * Poll buffer (QtNative -> C#), per record, 4-byte aligned: u16 event, u16 flags (0), u32 len, u32 feedbackId, payload;
 *   len = bytes of feedbackId + payload (without padding). Payload of each event: comment at vlqt_event.
 *
 * Resource status queue (vlqt_res_poll, vlqt.h), per record, 4-byte aligned: u16 event, u16 flags (0), u32 len, u64 id,
 *   payload; len = 8 + payload bytes (without padding). Ids are u64: index (low 32 bits) | generation (high 32 bits).
 *   Payload of each event: comment at vlqt_resource_event.
 *
 * Pure C header: compiles as C and C++.
 */
#ifndef VLQT_PROTOCOL_H
#define VLQT_PROTOCOL_H

/* One number for the command protocol (this file) and the C ABI (vlqt.h, vlqt_test.h): vlqt_app_get_abi_version() returns it.
 * Bump it on EVERY change to a constant, a struct layout or an exported signature (also additions); mirror it in Protocol.cs. */
#define VLQT_ABI_VERSION 46
#define VLQT_COMMAND_ALIGN 4
#define VLQT_HEADER_SIZE 8 /* command, poll record and resource record: u16 op/event, u16 flags (0), u32 len */
#define VLQT_MAX_COMMAND_PAYLOAD 67108864 /* cap of payloadLen (64 MB) */
#define VLQT_ROOT_ID 0
#define VLQT_UNIFORM_NAME_MAX 255 /* max UTF-8 bytes of a uniform or QML property name */
#define VLQT_LIST_VALUE_MAX_COUNT 65536 /* max elements of a LIST value; the decoders refuse more */

/* Fixed sizes of the wire format in bytes (payload parts; the header, VLQT_HEADER_SIZE, comes before). The decoder checks
 * lengths against them, CommandWriter and EventReader write and read with them, the unit tests compare the mirror. */
#define VLQT_CREATE_PAYLOAD 6 /* CREATE: u32 id, u16 type (the whole payload) */
#define VLQT_REPARENT_PAYLOAD 12 /* REPARENT: u32 id, u32 parent, u32 index (the whole payload) */
#define VLQT_BIND_PAYLOAD 8 /* BIND: u32 id, u32 feedbackId (the whole payload) */
#define VLQT_SET_FIELDS_SIZE 8 /* SET: u32 id, u16 prop, u16 valueType in front of the value */
/* SET_STYLE, SET_UNIFORMS, SET_QML_PROPERTIES, SET_EFFECT_CHAIN, SET_TEXT_STYLES: u32 id, u16 count, u16 flags in front of the entries */
#define VLQT_LIST_FIELDS_SIZE 8
/* Entry of SET_STYLE (u16 field, u8 state, u8 valueType), SET_UNIFORMS and SET_QML_PROPERTIES (u16 valueType, u16 nameLen)
 * in front of name and value */
#define VLQT_ENTRY_HEADER_SIZE 4
#define VLQT_TEXT_STYLE_ENTRY_HEADER_SIZE 8 /* entry of SET_TEXT_STYLES: u16 slot, u16 field, u8 valueType, 3 x u8 0 in front of the value */
#define VLQT_TEXT_STYLE_UNSET 0 /* valueType of a SET_TEXT_STYLES entry whose field becomes unset; no value follows */
#define VLQT_TEXT_STYLE_FIRST_SPAN_SLOT 13 /* first slot of SET_TEXT_STYLES for the styles of runs (SET_RICH_TEXT); 1..12 are the roles */
#define VLQT_SET_MODEL_FIELDS_SIZE 8 /* SET_MODEL: u32 id, u32 editCount in front of the edits */
#define VLQT_MODEL_EDIT_SIZE 16 /* edit of SET_MODEL: u32 kind, i32 a, i32 b, i32 c */
#define VLQT_RICH_TEXT_FIELDS_SIZE 8 /* SET_RICH_TEXT: u32 id, u32 runCount in front of the runs */
#define VLQT_RICH_TEXT_RUN_HEADER_SIZE 8 /* run of SET_RICH_TEXT: u16 kind, u16 slot, u16 role, u16 0 in front of text and link */
#define VLQT_EFFECT_CHAIN_LINK_HEADER_SIZE 8 /* effect chain link: u16 kind, u16 count, u32 bodyLen in front of the body */
#define VLQT_EFFECT_CHAIN_LINK_SHADER_FIXED_SIZE 20 /* SHADER link body after u16 template, u16 shaderCount and the shader ids: 4 x f32 padding, f32 strength */
#define VLQT_EVENT_FIELDS_SIZE 4 /* poll record after its header: u32 feedbackId in front of the payload */
#define VLQT_LIST_VALUE_HEADER_SIZE 8 /* LIST value: u16 elemType, u16 0, u32 count in front of the elements */
#define VLQT_FONT_VALUE_HEADER_SIZE 16 /* FONT value: f32 pixelSize, i32 weight, u8 italic, 3 x u8 0, u32 familyLen in front of the family */

/* Opcodes (u16) */
enum vlqt_op {
    VLQT_OP_CREATE = 1,
    VLQT_OP_DESTROY = 2,
    VLQT_OP_REPARENT = 3,
    VLQT_OP_SET = 4,
    VLQT_OP_BIND = 5,
    VLQT_OP_SET_CLEAR_COLOR = 6,
    VLQT_OP_RESET = 7,
    VLQT_OP_SET_STYLE = 8, /* resolved widget style */
    VLQT_OP_SET_CLEAR = 9, /* u32 clear: 1 = clear every frame, 0 = keep the previous frame */
    VLQT_OP_SET_SPACE = 10, /* u32 vlqt_space */
    /* 16.. commands of the effect and QML elements */
    VLQT_OP_SET_UNIFORMS = 16, /* ShaderEffect uniforms by name */
    VLQT_OP_SET_EFFECT_CHAIN = 17, /* effect chain of an element */
    VLQT_OP_SET_QML_PROPERTIES = 18, /* properties of a QmlElement's root by name */
    VLQT_OP_SET_TEXT_STYLES = 19, /* style table of a text element: field entries per slot */
    VLQT_OP_SET_RICH_TEXT = 20, /* run list of a RICH_TEXT element */
    VLQT_OP_SET_MODEL = 21 /* edits of the row model of an item view */
};

/* Value types of SET and of the entries of the list commands (u16) */
enum vlqt_value_type {
    VLQT_VALUE_TYPE_F32 = 1,
    VLQT_VALUE_TYPE_I32 = 2,
    VLQT_VALUE_TYPE_BOOL = 3,
    VLQT_VALUE_TYPE_COLOR = 4,
    VLQT_VALUE_TYPE_RECTF = 5,
    VLQT_VALUE_TYPE_MAT4 = 6,
    VLQT_VALUE_TYPE_STRING = 7,
    VLQT_VALUE_TYPE_REF = 8,
    VLQT_VALUE_TYPE_U64 = 9, /* u64, e.g. a resource id (IMAGE) */
    VLQT_VALUE_TYPE_F32_ARRAY = 10, /* u32 count, count x f32 (SHAPE points, dash pattern) */
    VLQT_VALUE_TYPE_PATH = 11,      /* u32 verbCount, u32 pointCount, verbs (u8, padded to 4), points (2 x f32 each) */
    VLQT_VALUE_TYPE_LIST = 12,      /* u16 elemType, u16 0, u32 count, elements (QML properties and signal arguments only) */
    VLQT_VALUE_TYPE_DATE_TIME = 13,  /* i64 ms since 1970-01-01 UTC, INT64_MIN = no date (QML values only) */
    VLQT_VALUE_TYPE_FONT = 14,      /* f32 pixelSize, i32 weight, u8 italic, 3 x u8 0, u32 familyLen, family (QML values only) */
    /* 16.. uniform values (SET_UNIFORMS) and MESH_RESOLUTION */
    VLQT_VALUE_TYPE_VEC2 = 16,  /* 2 x f32 */
    VLQT_VALUE_TYPE_VEC3 = 17,  /* 3 x f32 */
    VLQT_VALUE_TYPE_VEC4 = 18,  /* 4 x f32 (unlike COLOR not premultiplied by QtNative) */
    VLQT_VALUE_TYPE_IVEC2 = 19, /* 2 x i32 */
    VLQT_VALUE_TYPE_SAMPLER = 20, /* 8 bytes: sampler state of a sampler2D */
    /* 21.. SET_TEXT_STYLES values only (not SET values) */
    VLQT_VALUE_TYPE_TAG_F32_LIST = 21, /* u32 count, count x (u32 tag, f32 value): variable font axes */
    VLQT_VALUE_TYPE_TAG_U32_LIST = 22  /* u32 count, count x (u32 tag, u32 value): OpenType features */
};

/* Element type ids of CREATE (u16). 2, 8 and 16 are removed, keep them unused. */
enum vlqt_element_type {
    VLQT_ELEMENT_TYPE_GROUP = 1,
    VLQT_ELEMENT_TYPE_RECTANGLE = 3,
    VLQT_ELEMENT_TYPE_TEXT = 4,
    VLQT_ELEMENT_TYPE_IMAGE = 5,
    VLQT_ELEMENT_TYPE_ROW = 6,
    VLQT_ELEMENT_TYPE_COLUMN = 7,
    VLQT_ELEMENT_TYPE_VIDEO = 9,
    VLQT_ELEMENT_TYPE_BUTTON = 10, /* QtQuick.Controls Button (style Basic) */
    VLQT_ELEMENT_TYPE_SPIN_BOX = 11, /* QtQuick.Controls SpinBox (style Basic): node SpinBox, EVENT_VALUE i32 */
    VLQT_ELEMENT_TYPE_CHECK_BOX = 12, /* QtQuick.Controls CheckBox: node CheckBox, EVENT_VALUE bool */
    VLQT_ELEMENT_TYPE_SWITCH = 13,    /* QtQuick.Controls Switch: node Switch, EVENT_VALUE bool */
    VLQT_ELEMENT_TYPE_SLIDER = 14,    /* QtQuick.Controls Slider: EVENT_VALUE f32 */
    VLQT_ELEMENT_TYPE_TEXT_FIELD = 15, /* QtQuick.Controls TextField (single line): EVENT_VALUE string */
    VLQT_ELEMENT_TYPE_GRID = 17, /* QtQuick Grid positioner built in C++: columns, rows, flow direction, cell alignment */
    VLQT_ELEMENT_TYPE_FLOW = 18, /* QtQuick Flow positioner built in C++: wraps at its width (or height), line alignment */
    VLQT_ELEMENT_TYPE_RADIO_BUTTON = 19, /* QtQuick.Controls RadioButton, not autoExclusive: EVENT_CLICK, checked through VALUE bool */
    VLQT_ELEMENT_TYPE_ROUND_BUTTON = 20, /* QtQuick.Controls RoundButton: EVENT_CLICK like BUTTON */
    VLQT_ELEMENT_TYPE_TOOL_BUTTON = 21, /* QtQuick.Controls ToolButton (flat): EVENT_CLICK like BUTTON */
    VLQT_ELEMENT_TYPE_DELAY_BUTTON = 22, /* QtQuick.Controls DelayButton, not checkable: EVENT_CLICK on activation, EVENT_VALUE f32 progress */
    VLQT_ELEMENT_TYPE_TEXT_AREA = 23, /* QtQuick.Controls TextArea (multi-line) in a ScrollView: EVENT_VALUE string */
    VLQT_ELEMENT_TYPE_SHADER = 24, /* own item with .qsb shaders and uniforms by name */
    VLQT_ELEMENT_TYPE_QML = 25, /* loads a user .qml file, properties by name through SET_QML_PROPERTIES */
    VLQT_ELEMENT_TYPE_SHAPE = 26, /* QtQuick.Shapes Shape with one ShapePath: polyline, polygon or path, fill and stroke */
    VLQT_ELEMENT_TYPE_RICH_TEXT = 27, /* own item owning a QTextDocument (Html), drawn by QSGTextNode; the Text properties + TEXT_FORMAT */
    VLQT_ELEMENT_TYPE_COMBO_BOX = 28, /* QtQuick.Controls ComboBox, not editable: model from ITEMS, EVENT_VALUE i32 index on activated */
    VLQT_ELEMENT_TYPE_DIAL = 29, /* QtQuick.Controls Dial: EVENT_VALUE f32 on moved */
    VLQT_ELEMENT_TYPE_RANGE_SLIDER = 30, /* QtQuick.Controls RangeSlider: EVENT_VALUE vec2 (first, second) on moved of either handle */
    VLQT_ELEMENT_TYPE_TUMBLER = 31, /* QtQuick.Controls Tumbler: model from ITEMS, EVENT_VALUE i32 index on a user move */
    /* Input handlers 32..40: protocol objects attached to an element by REPARENT. */
    VLQT_ELEMENT_TYPE_HOVER_HANDLER = 32, /* Qt Quick HoverHandler: EVENT_HOVER (positions: Point handler) */
    VLQT_ELEMENT_TYPE_TAP_HANDLER = 33,   /* TapHandler (ReleaseWithinBounds): EVENT_PRESS, EVENT_CLICK, EVENT_TAP_COUNT, EVENT_LONG_PRESS */
    VLQT_ELEMENT_TYPE_POINT_HANDLER = 34, /* PointHandler: EVENT_ACTIVE, EVENT_POINTER while active; buttons 0: mouse hover */
    VLQT_ELEMENT_TYPE_WHEEL_HANDLER = 35, /* WheelHandler (target null): EVENT_WHEEL */
    VLQT_ELEMENT_TYPE_TOUCH_POINTS_HANDLER = 36, /* own handler (passive grabs): EVENT_TOUCH_POINTS, all points pressed in the item */
    VLQT_ELEMENT_TYPE_PINCH_HANDLER = 37, /* PinchHandler (target null): EVENT_ACTIVE, EVENT_PINCH; moves nothing */
    VLQT_ELEMENT_TYPE_DRAG_HANDLER = 38,  /* DragHandler (target null): EVENT_ACTIVE, EVENT_DRAG; moves the item by its drag offset */
    VLQT_ELEMENT_TYPE_LINK_HANDLER = 39,  /* links of a RICH_TEXT element only: EVENT_LINK_HOVERED, EVENT_LINK_CLICKED */
    VLQT_ELEMENT_TYPE_KEY_HANDLER = 40,   /* own handler (event filter at the item, makes it focusable): EVENT_KEY, EVENT_FOCUS */
    /* Elements again from 41. */
    VLQT_ELEMENT_TYPE_PROGRESS_BAR = 41,   /* QtQuick.Controls ProgressBar: display only, no events */
    VLQT_ELEMENT_TYPE_BUSY_INDICATOR = 42, /* QtQuick.Controls BusyIndicator: display only, no events */
    VLQT_ELEMENT_TYPE_PAGE_INDICATOR = 43, /* QtQuick.Controls PageIndicator: EVENT_VALUE i32 index on a click, only while INTERACTIVE */
    /* Navigation widgets 44..48: widgets with element children; QtNative attaches each child per type (protocol.md "Navigation"). */
    VLQT_ELEMENT_TYPE_TAB_BAR = 44,     /* QtQuick.Controls TabBar: children are the tabs, VALUE i32 currentIndex, EVENT_VALUE i32 on a user change */
    VLQT_ELEMENT_TYPE_TAB_BUTTON = 45,  /* QtQuick.Controls TabButton: a tab of a TabBar (TEXT, ENABLED), no events of its own */
    VLQT_ELEMENT_TYPE_SWIPE_VIEW = 46,  /* QtQuick.Controls SwipeView: children are the pages, VALUE i32 currentIndex, EVENT_VALUE i32 on a swipe */
    VLQT_ELEMENT_TYPE_STACK_VIEW = 47,  /* QtQuick.Controls StackView: children are the pages, VALUE i32 = depth - 1 (push/pop), no events */
    VLQT_ELEMENT_TYPE_DRAWER = 48,      /* QtQuick.Controls Drawer (popup in the window overlay): children are the content, VALUE bool open,
                                         * EVENT_VALUE bool on a user open/close */
    /* Popup widgets 49..50: hosts like the Drawer, drawn in the window overlay (protocol.md "Popup"). */
    VLQT_ELEMENT_TYPE_POPUP = 49,  /* QtQuick.Controls Popup at the place of its item: children are the content, VALUE bool open,
                                    * EVENT_VALUE bool on a close by Qt (Escape, press outside) */
    VLQT_ELEMENT_TYPE_DIALOG = 50, /* QtQuick.Controls Dialog centered in the window: children are the content, VALUE bool open,
                                    * EVENT_VALUE bool on a close by Qt, EVENT_DIALOG per button click and per close */
    /* Input handler again at 51: a protocol object attached to an element by REPARENT, like 32..40. */
    VLQT_ELEMENT_TYPE_TOOL_TIP_HANDLER = 51, /* QtQuick.Controls ToolTip at the item, shown on hover: EVENT_VALUE bool visible on change */
    /* Layout containers 52..57: hosts with element children that lie free in them like in a Group (protocol.md "Layout containers"). */
    VLQT_ELEMENT_TYPE_FRAME = 52,       /* QtQuick.Controls Frame: children are the content, PADDING */
    VLQT_ELEMENT_TYPE_PANE = 53,        /* QtQuick.Controls Pane: children are the content, PADDING */
    VLQT_ELEMENT_TYPE_GROUP_BOX = 54,   /* QtQuick.Controls GroupBox: children are the content, TITLE, PADDING */
    VLQT_ELEMENT_TYPE_PAGE = 55,        /* QtQuick.Controls Page: children are the content, the header and the footer (HEADER, FOOTER), TITLE, PADDING */
    VLQT_ELEMENT_TYPE_SCROLL_VIEW = 56, /* QtQuick.Controls ScrollView: children are the content, VALUE vec2 scroll position, EVENT_VALUE vec2 on a scroll */
    VLQT_ELEMENT_TYPE_SPLIT_VIEW = 57,  /* QtQuick.Controls SplitView: children are the panes, SIZES, EVENT_VALUE f32 array on a handle drag */
    /* Menu widgets 58..62 (protocol.md "Menu"). */
    VLQT_ELEMENT_TYPE_MENU = 58,           /* QtQuick.Controls Menu: a host like the Popup (or a submenu of a Menu, a menu of a MenuBar);
                                            * children are its items, VALUE bool open, EVENT_VALUE bool on an open or close by Qt */
    VLQT_ELEMENT_TYPE_MENU_ITEM = 59,      /* QtQuick.Controls MenuItem in a Menu: EVENT_CLICK per trigger, EVENT_VALUE bool on a toggle by the user */
    VLQT_ELEMENT_TYPE_MENU_BAR = 60,       /* QtQuick.Controls MenuBar in the layout: children are its Menus, no events */
    VLQT_ELEMENT_TYPE_MENU_SEPARATOR = 61, /* QtQuick.Controls MenuSeparator in a Menu: display only */
    VLQT_ELEMENT_TYPE_TOOL_SEPARATOR = 62, /* QtQuick.Controls ToolSeparator in the layout: display only */
    /* System dialogs 63..67 (QtQuick.Dialogs; native where the platform has one, else Qt's own in the window overlay): hosts without a
     * size like the Dialog, no children. VALUE bool open, EVENT_VALUE bool false on a close by the user, EVENT_DIALOG once per close,
     * EVENT_DIALOG_SELECTION before an accepting close (protocol.md "System dialogs"). */
    VLQT_ELEMENT_TYPE_FILE_DIALOG = 63,    /* FileDialog: TITLE, FILE_MODE, NAME_FILTERS, CURRENT_FOLDER, SELECTED_FILE; selection LIST of STRING */
    VLQT_ELEMENT_TYPE_FOLDER_DIALOG = 64,  /* FolderDialog: TITLE, CURRENT_FOLDER; selection LIST of one STRING */
    VLQT_ELEMENT_TYPE_COLOR_DIALOG = 65,   /* ColorDialog: TITLE, COLOR (start), SHOW_ALPHA; selection COLOR */
    VLQT_ELEMENT_TYPE_FONT_DIALOG = 66,    /* FontDialog: TITLE, FONT_FAMILY, FONT_SIZE, FONT_WEIGHT, FONT_ITALIC (start); selection FONT */
    VLQT_ELEMENT_TYPE_MESSAGE_DIALOG = 67, /* MessageDialog: TITLE, TEXT, INFORMATIVE_TEXT, DETAILED_TEXT, STANDARD_BUTTONS; no selection */
    /* Item views 68..73 (docs/design/item-views.md): the children are the contents of the delegate slots, child i in slot i. */
    VLQT_ELEMENT_TYPE_LIST_VIEW = 68, /* QtQuick ListView with reused delegates: SET_MODEL, SLOT_ROWS, ROW_HEIGHT, VALUE i32 current row,
                                       * SELECTION_MODE, SELECTION; EVENT_VIEW_SLOT, EVENT_VALUE i32 on a user change of the current row,
                                       * EVENT_VIEW_SELECTION, EVENT_VIEW_ACTIVATED */
    VLQT_ELEMENT_TYPE_GRID_VIEW = 69, /* QtQuick GridView with reused delegates, the ListView path: SET_MODEL, SLOT_ROWS, CELL_SIZE, FLOW,
                                       * VALUE i32 current cell, SELECTION_MODE, SELECTION; the events of LIST_VIEW */
    /* QtQuick TreeView with reused TreeViewDelegates, the ListView path on a tree built from the depths of SET_MODEL: rows are indices into the
     * outline (also of hidden rows); SLOT_ROWS, ROW_HEIGHT, INDENTATION, EXPANDED, VALUE i32 current row, SELECTION_MODE, SELECTION, style;
     * the events of LIST_VIEW and EVENT_VIEW_EXPANDED */
    VLQT_ELEMENT_TYPE_TREE_VIEW = 70,
    VLQT_ELEMENT_TYPE_TABLE_VIEW = 71, /* QtQuick TableView with reused delegates (one slot per cell), the ListView path: SET_MODEL (rows),
                                        * SLOT_ROWS, SLOT_COLUMNS, COLUMN_COUNT, COLUMN_WIDTHS, ROW_HEIGHT, VIEW_LINK, VALUE i32 current row,
                                        * CURRENT_COLUMN, SELECTION_MODE, SELECTION; the events of LIST_VIEW, EVENT_VIEW_SLOT_COLUMN and
                                        * EVENT_VIEW_CURRENT_COLUMN */
    VLQT_ELEMENT_TYPE_HORIZONTAL_HEADER_VIEW = 72, /* QtQuick.Controls HorizontalHeaderView following the TABLE_VIEW of the same VIEW_LINK (syncView):
                                                    * COLUMN_COUNT sections, HEADER_TITLES; no children */
    VLQT_ELEMENT_TYPE_VERTICAL_HEADER_VIEW = 73, /* QtQuick.Controls VerticalHeaderView, like HORIZONTAL_HEADER_VIEW for the rows */
    /* Delegate widgets 74..78 (protocol.md "Delegates"): TEXT, IMAGE (the icon), ENABLED, HIGHLIGHTED, no model knowledge; 78 SwipeDelegate. */
    VLQT_ELEMENT_TYPE_ITEM_DELEGATE = 74,   /* QtQuick.Controls ItemDelegate: EVENT_CLICK like BUTTON */
    VLQT_ELEMENT_TYPE_CHECK_DELEGATE = 75,  /* QtQuick.Controls CheckDelegate: VALUE bool checked, EVENT_VALUE bool on a toggle by the user */
    VLQT_ELEMENT_TYPE_RADIO_DELEGATE = 76,  /* QtQuick.Controls RadioDelegate, not autoExclusive: EVENT_CLICK, checked through VALUE bool like RADIO_BUTTON */
    VLQT_ELEMENT_TYPE_SWITCH_DELEGATE = 77, /* QtQuick.Controls SwitchDelegate: VALUE bool checked, EVENT_VALUE bool on a toggle by the user */
    /* QtQuick.Controls SwipeDelegate: LEFT_ACTION, RIGHT_ACTION, SWIPE_BEHAVIOR, CLOSE; EVENT_LEFT_ACTION, EVENT_RIGHT_ACTION when a swipe
     * completes, EVENT_VALUE f32 the swipe position -1..1 */
    VLQT_ELEMENT_TYPE_SWIPE_DELEGATE = 78
};

/* Property ids of SET (u16). 1..255 common to all items; type-specific ids start at 256 and are looked up per type, so one id
 * may serve several types. Blocks: 256.. Rectangle, 512.. Text, 544.. Image, 576.. Row/Column/Grid/Flow, 608.. reserved, 640.. size mode
 * of containers, 672.. Video, 704.. Controls (706.. value inputs), 768.. input handlers, 800.. reserved, 832.. MULTI keys (not
 * via SET), 896.. ShaderEffect, 928.. QmlElement, 960.. Shape. Geometry (size, anchor, transform) and the property blocks:
 * docs/contributing/protocol.md. */
enum vlqt_property {
    VLQT_PROPERTY_SIZE = 1,       /* vec2 (w, h), logical pixels */
    VLQT_PROPERTY_TRANSFORM = 2,
    VLQT_PROPERTY_OPACITY = 3,
    VLQT_PROPERTY_VISIBLE = 4,    /* bool, the Enabled pin (default true): false takes the item out of the scene */
    VLQT_PROPERTY_CLIP = 5,
    VLQT_PROPERTY_ANCHOR = 6,     /* i32 Qt::Alignment, default AlignLeft|AlignTop = 0x21 */
    VLQT_PROPERTY_DEBUG = 7, /* bool: draw this element in the window's debug overlay (not recursive) */
    VLQT_PROPERTY_COLOR = 256,
    VLQT_PROPERTY_RADIUS = 257,
    VLQT_PROPERTY_BORDER_COLOR = 258,
    VLQT_PROPERTY_BORDER_WIDTH = 259,
    VLQT_PROPERTY_TEXT = 512,
    VLQT_PROPERTY_FONT_FAMILY = 513,
    VLQT_PROPERTY_FONT_SIZE = 514,
    VLQT_PROPERTY_FONT_WEIGHT = 515,
    VLQT_PROPERTY_FONT_ITALIC = 516,
    VLQT_PROPERTY_HORIZONTAL_ALIGNMENT = 517,
    VLQT_PROPERTY_VERTICAL_ALIGNMENT = 518,
    VLQT_PROPERTY_WRAP_MODE = 519,
    VLQT_PROPERTY_ELIDE = 520,
    VLQT_PROPERTY_LINE_HEIGHT = 521,
    VLQT_PROPERTY_LETTER_SPACING = 522,
    VLQT_PROPERTY_FONT_SIZE_MODE = 523,
    VLQT_PROPERTY_RENDER_TYPE = 524, /* i32, Text and Rich Text: 0 distance field (default), 1 curve, 2 native */
    VLQT_PROPERTY_TEXT_FORMAT = 525, /* i32, Rich Text: 0 plain text, 1 Html (default) */
    VLQT_PROPERTY_SOURCE = 544,
    VLQT_PROPERTY_FILL_MODE = 545, /* i32 vlqt_fill_mode, Image and Video (Video: no TILE) */
    VLQT_PROPERTY_SMOOTH = 546,
    VLQT_PROPERTY_IMAGE = 547, /* u64 image resource id, 0 = no image */
    VLQT_PROPERTY_SPACING = 576,
    VLQT_PROPERTY_PADDING = 577, /* f32, Row, Column, Grid, Flow (default 0); Frame, Pane, GroupBox, Page, ScrollView: < 0 = the style's (default -1) */
    VLQT_PROPERTY_CHILD_ALIGNMENT = 578,
    VLQT_PROPERTY_COLUMNS = 579,        /* i32, Grid: column count, <= 0 = from ROWS and the child count (default 3) */
    VLQT_PROPERTY_ROWS = 580,           /* i32, Grid: row count, <= 0 = from COLUMNS and the child count (default 0) */
    VLQT_PROPERTY_FLOW_DIRECTION = 581, /* i32, Grid and Flow: 0 left to right (default), 1 top to bottom */
    VLQT_PROPERTY_AUTO_SIZE = 640,
    VLQT_PROPERTY_PLAYING = 672,
    VLQT_PROPERTY_LOOP = 673,
    VLQT_PROPERTY_PLAYBACK_RATE = 674,
    VLQT_PROPERTY_VOLUME = 675,
    VLQT_PROPERTY_KEEP_LAST_FRAME = 676,
    VLQT_PROPERTY_AUDIO_TAP = 677, /* u64 audio tap resource id (VLQT_RESOURCE_KIND_AUDIO_TAP), 0 = none (Qt's own output) */
    VLQT_PROPERTY_ENABLED = 704,
    VLQT_PROPERTY_AUTO_REPEAT = 705,
    /* value of a value input (SpinBox, ComboBox, Tumbler, PageIndicator, TabBar, SwipeView, StackView i32; ListView and GridView i32 current row, -1 = none;
     * CheckBox/Switch, Drawer, Popup, Dialog, Menu (open), MenuItem (checked) bool; Slider, Dial, ProgressBar f32; RangeSlider vec2;
     * ScrollView vec2 scroll position in logical pixels; TextField, TextArea string), no EVENT_VALUE echo */
    VLQT_PROPERTY_VALUE = 706,
    VLQT_PROPERTY_MINIMUM = 707, /* SpinBox i32 (default INT32_MIN), Slider, Dial, RangeSlider, ProgressBar (from) f32 (default 0) */
    VLQT_PROPERTY_MAXIMUM = 708, /* SpinBox i32 (default INT32_MAX), Slider, Dial, RangeSlider, ProgressBar (to) f32 (default 1) */
    /* SpinBox i32 step of +/-, arrow keys and wheel (default 1), Slider, Dial, RangeSlider f32 (default 0 = continuous) */
    VLQT_PROPERTY_STEP = 709,
    VLQT_PROPERTY_EDITABLE = 710, /* bool, SpinBox: the value can be typed (default true); TextField, TextArea: not readOnly (default true) */
    VLQT_PROPERTY_ORIENTATION = 711, /* i32 Qt::Orientation, Slider, RangeSlider, SwipeView, SplitView: 1 horizontal (default), 2 vertical;
                                      * ToolSeparator: default 2 vertical */
    VLQT_PROPERTY_PLACEHOLDER = 712, /* string, TextField, TextArea placeholderText shown while empty (default empty) */
    VLQT_PROPERTY_DELAY = 713, /* f32 seconds, DelayButton: hold time until activation (default 0.3) */
    /* bool, TextArea: wrap at word boundaries or anywhere (default true); Dial: wrap past Max (default false); Tumbler (default true) */
    VLQT_PROPERTY_WRAP = 714,
    VLQT_PROPERTY_INPUT_MODE = 715, /* i32 Dial.InputMode: 0 circular (default), 1 horizontal, 2 vertical */
    VLQT_PROPERTY_ITEMS = 716, /* LIST of STRING, ComboBox + Tumbler model (default empty); the current index follows as VALUE */
    VLQT_PROPERTY_VISIBLE_ITEM_COUNT = 717, /* i32 >= 1, Tumbler (default 5) */
    VLQT_PROPERTY_INDETERMINATE = 718, /* bool, ProgressBar: busy animation instead of the value (default false) */
    VLQT_PROPERTY_RUNNING = 719, /* bool, BusyIndicator: shown and animated (default true) */
    VLQT_PROPERTY_COUNT = 720, /* i32 >= 0, PageIndicator: number of pages (default 0) */
    /* bool, PageIndicator: a click on a dot sends EVENT_VALUE (default false); SwipeView: swiping (default true); Drawer: edge drag and
     * close on Escape or a press outside (default true) */
    VLQT_PROPERTY_INTERACTIVE = 721,
    VLQT_PROPERTY_EDGE = 722,  /* i32 Qt::Edge, Drawer: 1 top, 2 left (default), 4 right, 8 bottom */
    /* bool, dims the window and blocks input below it: Drawer and Dialog (default true), Popup (default false) */
    VLQT_PROPERTY_MODAL = 723,
    /* i32 QQuickPopup::ClosePolicy, Popup and Dialog: 0x10 CloseOnEscape | 0x01 CloseOnPressOutside (default 0x11), 0 = only VALUE closes */
    VLQT_PROPERTY_CLOSE_POLICY = 724,
    /* string, Dialog, GroupBox, Page: title in the header, empty = no header (default empty); Menu: its entry in a MenuBar or a Menu
     * (default empty); system dialogs: window title, empty = the platform's */
    VLQT_PROPERTY_TITLE = 725,
    /* i32 QPlatformDialogHelper::StandardButtons, Dialog: the buttons of the footer (default Ok | Cancel = 0x00400400), 0 = no footer;
     * MessageDialog: its buttons (default Ok = 0x00000400) */
    VLQT_PROPERTY_STANDARD_BUTTONS = 726,
    VLQT_PROPERTY_HEADER = 727, /* i32, Page: index of the header among the element children, -1 = none (default -1) */
    VLQT_PROPERTY_FOOTER = 728, /* i32, Page: index of the footer among the element children, -1 = none (default -1) */
    /* i32 Qt::ScrollBarPolicy, ScrollView, per axis: 0 as needed (default), 1 always off, 2 always on */
    VLQT_PROPERTY_HORIZONTAL_SCROLL_BAR = 729,
    VLQT_PROPERTY_VERTICAL_SCROLL_BAR = 730,
    VLQT_PROPERTY_SCROLL_BAR_KIND = 731, /* i32, ScrollView: 0 ScrollBar (default), 1 ScrollIndicator */
    /* f32 array, SplitView: preferred size of each pane in child order along ORIENTATION (logical pixels); a missing entry or one <= 0 =
     * Qt's (implicit size, the last pane fills); empty = Qt's distribution (default) */
    VLQT_PROPERTY_SIZES = 732,
    VLQT_PROPERTY_CHECKABLE = 736, /* bool, MenuItem: a trigger toggles VALUE (bool checked) (default false) */
    /* 737..745 are reserved for the menu widgets */
    /* System dialogs 746..755. They also take TITLE, STANDARD_BUTTONS (MessageDialog), TEXT (MessageDialog), COLOR (ColorDialog: start
     * color, default opaque white) and FONT_FAMILY, FONT_SIZE, FONT_WEIGHT, FONT_ITALIC (FontDialog: start font, as at Text). */
    VLQT_PROPERTY_FILE_MODE = 746,        /* i32 FileDialog.FileMode: 0 OpenFile (default), 1 OpenFiles, 2 SaveFile */
    /* LIST of STRING, FileDialog: name filters like "Images (*.png *.jpg)", the first is selected (default empty = all files) */
    VLQT_PROPERTY_NAME_FILTERS = 747,
    VLQT_PROPERTY_CURRENT_FOLDER = 748,   /* string, FileDialog + FolderDialog: local path of the start folder, empty = the platform's (default) */
    VLQT_PROPERTY_SELECTED_FILE = 749,    /* string, FileDialog: local path or file name selected at the start (SaveFile: the suggested name) */
    VLQT_PROPERTY_SHOW_ALPHA = 750,       /* bool, ColorDialog: alpha can be edited (ColorDialog.ShowAlphaChannel, default false) */
    VLQT_PROPERTY_INFORMATIVE_TEXT = 751, /* string, MessageDialog: text below TEXT (default empty) */
    VLQT_PROPERTY_DETAILED_TEXT = 752,    /* string, MessageDialog: text behind a details button (default empty = no button) */
    /* 753..755 reserved for system dialogs */
    /* Item views 756..767. LIST of I32, TreeView: the expanded items, indices into the outline, any order; an item without children or under a
     * collapsed one is kept and shows expanded once it can (default none); no EVENT_VIEW_EXPANDED echo */
    VLQT_PROPERTY_EXPANDED = 756,
    /* LIST of I32, ListView and GridView: per slot the row its child was
     * built for (-1 = none); a slot shows its child only while it shows that row */
    VLQT_PROPERTY_SLOT_ROWS = 757,
    /* f32 >= 0, ListView and TreeView: height of every row, logical pixels (default 40); 0 = each row is as high as its content */
    VLQT_PROPERTY_ROW_HEIGHT = 758,
    /* i32 vlqt_selection_mode, ListView and GridView: what taps and keys select (default SINGLE) */
    VLQT_PROPERTY_SELECTION_MODE = 759,
    /* LIST of I32, ListView and GridView: the selected rows, any order, rows outside the model ignored (default none); no EVENT_VIEW_SELECTION
     * echo */
    VLQT_PROPERTY_SELECTION = 760,
    /* vec2 > 0, GridView: size of every cell, logical pixels (default 100 x 100) */
    VLQT_PROPERTY_CELL_SIZE = 761,
    /* i32, GridView: 0 fills rows from left to right (default), 1 fills columns from top to bottom */
    VLQT_PROPERTY_FLOW = 762,
    /* 763 reserved for GridView, 765 for TreeView */
    /* f32 >= 0, TreeView: the indentation of each level of depth, logical pixels (default 20) */
    VLQT_PROPERTY_INDENTATION = 764,
    /* i32 key, TABLE_VIEW, HORIZONTAL_HEADER_VIEW, VERTICAL_HEADER_VIEW: a table has the key it is found under, a header view the key of the
     * table it follows (syncView); 0 = none. The keys are unique per process (C# counts them), the link is made when both exist. */
    VLQT_PROPERTY_VIEW_LINK = 766,
    /* i32 >= 0, TABLE_VIEW: number of columns (default 0); HORIZONTAL_HEADER_VIEW / VERTICAL_HEADER_VIEW: number of sections (columns /
     * rows) it shows (default 0) */
    VLQT_PROPERTY_COLUMN_COUNT = 767,
    /* 768 is reserved */
    VLQT_PROPERTY_ACCEPTED_BUTTONS = 769, /* i32 Qt::MouseButtons, Tap + Point + Drag handler (default Qt::LeftButton; Point 0: hover) */
    VLQT_PROPERTY_ACCEPTED_DEVICES = 770, /* i32 QInputDevice::DeviceTypes, Tap + Point + Wheel + Drag + Touch Points + Pinch handler (default: Qt's = all) */
    VLQT_PROPERTY_MOVES_ELEMENT = 771,    /* bool, Drag handler: the drag moves the item by its drag offset (default true; false: report only) */
    VLQT_PROPERTY_DRAG_AXIS = 772,        /* i32, Drag handler: 0 both axes (default), 1 x only, 2 y only */
    VLQT_PROPERTY_DRAG_LIMITS = 773,      /* rectf, Drag handler: minX, minY, maxX, maxY of the drag offset (logical pixels, +-inf = none) */
    VLQT_PROPERTY_MINIMUM_POINT_COUNT = 774, /* i32 >= 2, Pinch handler (default 2) */
    VLQT_PROPERTY_MAXIMUM_POINT_COUNT = 775, /* i32 >= 2, Pinch handler (default 2); more points: the gesture pauses */
    VLQT_PROPERTY_OCCLUSION = 776,        /* bool, Touch Points handler: ignore presses an element on top grabs (default true) */
    VLQT_PROPERTY_FOCUS_ON_PRESS = 777,   /* bool, Key handler: a press inside the item gives it the keyboard focus (default true) */
    VLQT_PROPERTY_TAKE_FOCUS = 778,       /* bool, Key handler: the change from false to true gives the item the keyboard focus (default false) */
    /* ToolTip handler: TEXT (string, default empty), DELAY (f32 seconds until it shows on hover, default 0.5), VALUE (bool, shows or
     * hides it, default false) and TIMEOUT. */
    VLQT_PROPERTY_TIMEOUT = 779,          /* f32 seconds, ToolTip handler: hides the tip after this time (default 0 = until the hover ends) */
    /* Delegate widgets 780..789 (ITEM_DELEGATE 74 .. SWIPE_DELEGATE 78); they also take TEXT, ENABLED, IMAGE (the icon, 0 = none) and VALUE
     * (not SWIPE_DELEGATE). */
    VLQT_PROPERTY_HIGHLIGHTED = 780,      /* bool, delegates: the current row, its frame tinted with the TrackFill color (default false) */
    /* string, SWIPE_DELEGATE: the label of the action behind the row on the left / right; empty = that side cannot be swiped (default
     * empty). Swiping right reveals the left action. */
    VLQT_PROPERTY_LEFT_ACTION = 781,
    VLQT_PROPERTY_RIGHT_ACTION = 782,
    /* i32 vlqt_swipe_behavior, SWIPE_DELEGATE: what the delegate does when a swipe completes (default STAY_OPEN) */
    VLQT_PROPERTY_SWIPE_BEHAVIOR = 783,
    /* i32 counter, SWIPE_DELEGATE: a new value closes the swipe (animated back to position 0) */
    VLQT_PROPERTY_CLOSE = 784,
    /* 785..789 reserved for the delegate widgets */
    /* 790..799 table views */
    /* f32 array, TABLE_VIEW: width of each column in logical pixels, > 0 (a column without an entry has the default width of 100) */
    VLQT_PROPERTY_COLUMN_WIDTHS = 790,
    /* LIST of STRING, HORIZONTAL_HEADER_VIEW / VERTICAL_HEADER_VIEW: the title of each section (a section without an entry has an empty one) */
    VLQT_PROPERTY_HEADER_TITLES = 791,
    /* i32, TABLE_VIEW: the current column, -1 = none (default); no EVENT_VIEW_CURRENT_COLUMN echo */
    VLQT_PROPERTY_CURRENT_COLUMN = 792,
    /* LIST of I32, TABLE_VIEW: per slot the column its child was built for (-1 = none); a slot shows its child only while it shows that
     * row (SLOT_ROWS) and that column */
    VLQT_PROPERTY_SLOT_COLUMNS = 793,
    /* 794..799 reserved for table views */
    /* 832 ... 855: keys of MULTI links, vlqt_multi_effect_key below; not settable by SET */
    /* 896.. ShaderEffect (it also takes SOURCE and AUTO_SIZE) */
    VLQT_PROPERTY_FRAGMENT_SHADER = 896,  /* u64 shader resource id (stage FRAGMENT), 0 = none */
    VLQT_PROPERTY_VERTEX_SHADER = 897,    /* u64 shader resource id (stage VERTEX), 0 = Qt's default vertex shader */
    VLQT_PROPERTY_BLENDING = 898,         /* bool, premultiplied alpha blending (default true) */
    VLQT_PROPERTY_MESH_RESOLUTION = 899,  /* ivec2, grid subdivisions x, y >= 1 (default 1, 1) */
    /* 928.. QmlElement */
    VLQT_PROPERTY_QML_SOURCE = 928,       /* string, absolute path of the .qml file, empty = nothing loaded; a new path forgets the property values */
    VLQT_PROPERTY_QML_RELOAD = 929,       /* i32 counter, a new value reloads the same file */
    /* 960.. Shape: lengths in logical pixels, dash and offset in stroke-width units */
    VLQT_PROPERTY_SHAPE_POINTS = 960,       /* f32 array, x,y pairs */
    VLQT_PROPERTY_SHAPE_CLOSED = 961,       /* bool, close the point list */
    VLQT_PROPERTY_SHAPE_PATH = 962,         /* path, verbs + points */
    VLQT_PROPERTY_SHAPE_FILL = 963,         /* color, fill color */
    VLQT_PROPERTY_SHAPE_STROKE_COLOR = 964, /* color */
    VLQT_PROPERTY_SHAPE_STROKE_WIDTH = 965, /* f32, < 0 = no stroke */
    VLQT_PROPERTY_SHAPE_CAP = 966,          /* i32, 0 Flat, 1 Square, 2 Round */
    VLQT_PROPERTY_SHAPE_JOIN = 967,         /* i32, 0 Miter, 1 Bevel, 2 Round */
    VLQT_PROPERTY_SHAPE_MITER_LIMIT = 968,  /* f32 */
    VLQT_PROPERTY_SHAPE_DASH = 969,         /* f32 array, empty = solid; stroke-width units */
    VLQT_PROPERTY_SHAPE_DASH_OFFSET = 970,  /* f32, stroke-width units */
    VLQT_PROPERTY_SHAPE_TRIM_START = 971,   /* f32, 0..1 */
    VLQT_PROPERTY_SHAPE_TRIM_END = 972,     /* f32, 0..1 */
    VLQT_PROPERTY_SHAPE_TRIM_OFFSET = 973,  /* f32 */
    VLQT_PROPERTY_SHAPE_FILL_RULE = 974     /* i32, 0 NonZero, 1 EvenOdd */
};

/* Keys of the entries of a MULTI link of SET_EFFECT_CHAIN (u16): the values of one MultiEffect run, Qt's defaults.
 * Not settable by SET; the numbers continue the block 832 of vlqt_property. */
enum vlqt_multi_effect_key {
    /* 832 unused */
    VLQT_MULTI_EFFECT_KEY_BLUR_ENABLED = 833,       /* bool (default false) */
    VLQT_MULTI_EFFECT_KEY_BLUR = 834,               /* f32 0..1 */
    VLQT_MULTI_EFFECT_KEY_BLUR_MAX = 835,           /* i32 DIP (default 32), switches shaders */
    VLQT_MULTI_EFFECT_KEY_BLUR_MULTIPLIER = 836,    /* f32 (default 0) */
    VLQT_MULTI_EFFECT_KEY_SHADOW_ENABLED = 837,     /* bool (default false) */
    VLQT_MULTI_EFFECT_KEY_SHADOW_COLOR = 838,       /* color (default black) */
    VLQT_MULTI_EFFECT_KEY_SHADOW_HORIZONTAL_OFFSET = 839, /* f32 logical pixels */
    VLQT_MULTI_EFFECT_KEY_SHADOW_VERTICAL_OFFSET = 840,   /* f32 logical pixels */
    VLQT_MULTI_EFFECT_KEY_SHADOW_BLUR = 841,        /* f32 0..1 (default 1) */
    VLQT_MULTI_EFFECT_KEY_SHADOW_SCALE = 842,       /* f32 (default 1) */
    VLQT_MULTI_EFFECT_KEY_BRIGHTNESS = 843,         /* f32 -1..1 */
    VLQT_MULTI_EFFECT_KEY_CONTRAST = 844,           /* f32 -1..1 */
    VLQT_MULTI_EFFECT_KEY_SATURATION = 845,         /* f32 -1..1 */
    VLQT_MULTI_EFFECT_KEY_COLORIZATION = 846,       /* f32 0..1 */
    VLQT_MULTI_EFFECT_KEY_COLORIZATION_COLOR = 847, /* color (default red) */
    VLQT_MULTI_EFFECT_KEY_AUTO_PADDING = 848,       /* bool autoPaddingEnabled (default true) */
    VLQT_MULTI_EFFECT_KEY_PADDING_RECT = 849,       /* rectf paddingRect in logical pixels (x left, y top, w right, h bottom), with AUTO_PADDING off */
    VLQT_MULTI_EFFECT_KEY_MASK_SOURCE = 850,        /* ref: mask element object, 0 = no mask */
    VLQT_MULTI_EFFECT_KEY_MASK_THRESHOLD_MIN = 851, /* f32 0..1 (default 0) */
    VLQT_MULTI_EFFECT_KEY_MASK_SPREAD_AT_MIN = 852, /* f32 0..1 (default 0) */
    VLQT_MULTI_EFFECT_KEY_MASK_THRESHOLD_MAX = 853, /* f32 0..1 (default 1) */
    VLQT_MULTI_EFFECT_KEY_MASK_SPREAD_AT_MAX = 854, /* f32 0..1 (default 0) */
    VLQT_MULTI_EFFECT_KEY_MASK_INVERTED = 855      /* bool (default false) */
};

/* Path verbs of VLQT_VALUE_TYPE_PATH (u8) */
enum vlqt_path_verb {
    VLQT_VERB_MOVE = 0,  /* 1 point */
    VLQT_VERB_LINE = 1,  /* 1 point */
    VLQT_VERB_QUAD = 2,  /* 2 points: control, end */
    VLQT_VERB_CUBIC = 3, /* 3 points: control 1, control 2, end */
    VLQT_VERB_CLOSE = 4  /* 0 points */
};

/* SET_UNIFORMS flags (u16, bit mask) */
enum vlqt_uniform_set {
    VLQT_UNIFORM_SET_CLEAR = 1 /* empty the element's uniform table before applying the entries (full send) */
};

/* Link kinds of SET_EFFECT_CHAIN (u16) */
enum vlqt_effect_chain_link {
    VLQT_EFFECT_CHAIN_LINK_MULTI = 1, /* one MultiEffect run: vlqt_multi_effect_key entries */
    VLQT_EFFECT_CHAIN_LINK_SHADER = 2 /* filter shader link: template, shader ids, padding, strength (PYRAMID radius), uniforms */
};

/* Pass templates of a SHADER link (u16); the passes: docs/contributing/protocol.md, docs/effects-and-shaders.md */
enum vlqt_effect_template {
    VLQT_EFFECT_TEMPLATE_SINGLE = 1,   /* one pass of the shader over the input */
    VLQT_EFFECT_TEMPLATE_TWO_PASS = 2, /* the shader twice: passIndex 0, then 1 (motion blurs) */
    VLQT_EFFECT_TEMPLATE_PYRAMID = 3   /* prefilter, pyramid_down/up stages, composite (Glow, InnerShadow) */
};

/* SET_STYLE flags (u16, bit mask) */
enum vlqt_style_set {
    VLQT_STYLE_SET_CLEAR = 1 /* empty the element's style table before applying the entries (full send) */
};

/* Style states (u8 of a SET_STYLE entry). Every field exists per state; rank and fallback: docs/contributing/protocol.md. */
enum vlqt_style_state {
    VLQT_STYLE_STATE_NORMAL = 0,
    VLQT_STYLE_STATE_HOVERED = 1,
    VLQT_STYLE_STATE_PRESSED = 2,
    VLQT_STYLE_STATE_DISABLED = 3,
    VLQT_STYLE_STATE_CHECKED = 4
};

/* Style fields (u16 of a SET_STYLE entry), grouped by part: colors 1.., Frame 32.., Indicator 96.., Track 128..
 * The value type per field is fixed (comment). Lengths in logical pixels. What the parts are: docs/contributing/protocol.md.
 * 3 and 64..66 (the old text fields) are retired: the text of a widget goes as SET_TEXT_STYLES. */
enum vlqt_style_field {
    VLQT_STYLE_FIELD_FRAME_COLOR = 1,        /* color */
    VLQT_STYLE_FIELD_BORDER_COLOR = 2,       /* color, border of Frame and Indicator */
    VLQT_STYLE_FIELD_INDICATOR_COLOR = 4,    /* color */
    VLQT_STYLE_FIELD_TRACK_COLOR = 5,        /* color */
    VLQT_STYLE_FIELD_TRACK_FILL_COLOR = 6,   /* color */
    VLQT_STYLE_FIELD_FRAME_RADIUS = 32,      /* f32 */
    VLQT_STYLE_FIELD_FRAME_BORDER_WIDTH = 33, /* f32 */
    VLQT_STYLE_FIELD_FRAME_PADDING_X = 34,   /* f32, left and right */
    VLQT_STYLE_FIELD_FRAME_PADDING_Y = 35,   /* f32, top and bottom */
    VLQT_STYLE_FIELD_FRAME_MIN_WIDTH = 36,   /* f32, lower bound of the implicit width (AUTO_SIZE) */
    VLQT_STYLE_FIELD_FRAME_MIN_HEIGHT = 37,  /* f32, lower bound of the implicit height (AUTO_SIZE) */
    VLQT_STYLE_FIELD_INDICATOR_SIZE = 96,    /* f32, edge length (Switch knob, CheckBox box, Slider handle) */
    VLQT_STYLE_FIELD_INDICATOR_RADIUS = 97,  /* f32 */
    VLQT_STYLE_FIELD_INDICATOR_BORDER_WIDTH = 98, /* f32 */
    VLQT_STYLE_FIELD_TRACK_THICKNESS = 128,  /* f32 */
    VLQT_STYLE_FIELD_TRACK_RADIUS = 129      /* f32 */
};

/* SET_TEXT_STYLES flags (u16, bit mask) */
enum vlqt_text_style_set {
    VLQT_TEXT_STYLE_SET_CLEAR = 1 /* empty every slot of the element's style table before applying the entries (full send) */
};

/* Fields of a SET_TEXT_STYLES entry (u16) with their one value type. Lengths in logical pixels. */
enum vlqt_text_style_field {
    VLQT_TEXT_STYLE_FIELD_FONT_FAMILY = 1,    /* string, "" = the default family of the app */
    VLQT_TEXT_STYLE_FIELD_FONT_SIZE = 2,      /* f32, pixel size (the apply keeps it >= 1) */
    VLQT_TEXT_STYLE_FIELD_WEIGHT = 3,         /* i32, 1..1000 (the apply clamps) */
    VLQT_TEXT_STYLE_FIELD_ITALIC = 4,         /* bool */
    VLQT_TEXT_STYLE_FIELD_COLOR = 5,          /* color, straight alpha */
    VLQT_TEXT_STYLE_FIELD_LINE_HEIGHT = 6,    /* f32, proportional (1 = font line height) */
    VLQT_TEXT_STYLE_FIELD_LETTER_SPACING = 7, /* f32, extra space between letters */
    VLQT_TEXT_STYLE_FIELD_UNDERLINE = 8,      /* bool */
    VLQT_TEXT_STYLE_FIELD_STRIKEOUT = 9,      /* bool */
    VLQT_TEXT_STYLE_FIELD_VARIABLE_AXES = 10, /* TAG_F32_LIST */
    VLQT_TEXT_STYLE_FIELD_FEATURES = 11       /* TAG_U32_LIST */
};

/* Kinds of a SET_MODEL edit (u32). */
enum vlqt_model_edit {
    VLQT_MODEL_EDIT_RESET = 1,  /* a = row count */
    VLQT_MODEL_EDIT_INSERT = 2, /* a = at, b = count > 0 */
    VLQT_MODEL_EDIT_REMOVE = 3, /* a = at, b = count > 0 */
    VLQT_MODEL_EDIT_MOVE = 4    /* a = from, b = to (index of the first moved row after the move, != from), c = count > 0 */
};

/* SELECTION_MODE of an item view (i32): what taps and keys select. */
enum vlqt_selection_mode {
    VLQT_SELECTION_MODE_NONE = 0,    /* nothing; the selection from SELECTION is still kept */
    VLQT_SELECTION_MODE_SINGLE = 1,  /* one row: a tap or a key move selects the current row */
    VLQT_SELECTION_MODE_MULTI = 2,   /* a tap or Space toggles a row; key moves select nothing */
    VLQT_SELECTION_MODE_EXTENDED = 3 /* a tap selects one row, Ctrl+tap toggles, Shift+tap or Shift+key selects the range from the anchor */
};

/* Kinds of a SET_RICH_TEXT run (u16). */
enum vlqt_rich_text_run {
    VLQT_RICH_TEXT_RUN_SPAN = 1,      /* text with its style, role and link */
    VLQT_RICH_TEXT_RUN_PARAGRAPH = 2, /* starts a block with its style and role; text and link are ignored */
    VLQT_RICH_TEXT_RUN_LINE_BREAK = 3 /* a line break (U+2028) in the block; text, slot, role and link are ignored */
};

/* Roles of a RICH_TEXT element (u16) = the slot of the role's style in SET_TEXT_STYLES; slot 0 is the Style pin, slots from
 * VLQT_TEXT_STYLE_FIRST_SPAN_SLOT on are the styles of runs. Mirror: Protocol.TextRole, public enum TextRole (VL.Qt.Elements). A role style
 * lays its set fields over the tags of the role in Html (cascade: pins < Style < role < style="" in the text). */
enum vlqt_text_role {
    VLQT_TEXT_ROLE_STRONG = 1,    /* <b>, <strong> */
    VLQT_TEXT_ROLE_EMPHASIS = 2,  /* <i>, <em> */
    VLQT_TEXT_ROLE_H1 = 3,        /* <h1> .. <h6>: H1 + level - 1 */
    VLQT_TEXT_ROLE_H2 = 4,
    VLQT_TEXT_ROLE_H3 = 5,
    VLQT_TEXT_ROLE_H4 = 6,
    VLQT_TEXT_ROLE_H5 = 7,
    VLQT_TEXT_ROLE_H6 = 8,
    VLQT_TEXT_ROLE_CODE = 9,      /* <code>, <pre>, <tt> */
    VLQT_TEXT_ROLE_LINK = 10,     /* <a href> */
    VLQT_TEXT_ROLE_QUOTE = 11,    /* <blockquote> */
    VLQT_TEXT_ROLE_LIST_ITEM = 12 /* <li> */
};

/* Event ids of the poll buffer (u16), with the payload after the feedbackId. Meaning: docs/contributing/protocol.md. */
enum vlqt_event {
    VLQT_EVENT_MEASURED = 1, /* 2 x f32 (w, h) */
    VLQT_EVENT_SCENE_BOUNDS = 2, /* 4 x f32 (x, y, w, h) */
    VLQT_EVENT_HOVER = 3, /* u8 0/1 */
    VLQT_EVENT_PRESS = 4, /* u8 0/1 */
    VLQT_EVENT_CLICK = 5, /* u32 count */
    VLQT_EVENT_POINTER = 6, /* 2 x f32 (x, y) */
    VLQT_EVENT_MEDIA = 7, /* 2 x f32 (position, duration) in seconds */
    VLQT_EVENT_WINDOW_GEOMETRY = 8, /* feedbackId 0; 28 bytes: f32 x, y, w, h, u32 flags (vlqt_window_state), f32 client x, y */
    VLQT_EVENT_ERROR = 9, /* UTF-8 error text of the element (no terminator), empty = cleared */
    VLQT_EVENT_TAP_COUNT = 10, /* u32 tapCount */
    VLQT_EVENT_LONG_PRESS = 11, /* u32 count */
    VLQT_EVENT_ACTIVE = 12, /* u8 0/1 */
    VLQT_EVENT_WHEEL = 13, /* 2 x f32 notches (angleDelta / 120) */
    VLQT_EVENT_DRAG = 14, /* 2 x f32 translation (parent space) */
    VLQT_EVENT_TOUCH_POINTS = 15, /* u32 count + count x (u32 id, f32 x, f32 y, f32 pressure, f32 w, f32 h) */
    VLQT_EVENT_PINCH = 16, /* 6 x f32 scale, rotation (degrees, clockwise), translation x, y, pivot x, y (parent space) */
    VLQT_EVENT_VALUE = 17, /* u16 valueType (I32, F32, BOOL, STRING, VEC2 or F32_ARRAY), u16 0, value like SET */
    VLQT_EVENT_QML_PROPERTY = 18, /* u16 nameLen, u16 valueType, name, padding to 4, value like SET (the types of SET_QML_PROPERTIES) */
    VLQT_EVENT_QML_SIGNAL = 19,   /* u16 nameLen, u16 argCount, name, padding to 4, argCount x (u16 valueType, u16 0, value, padding to 4) */
    VLQT_EVENT_LINK_HOVERED = 20, /* UTF-8 address of the link under the mouse (no terminator), empty = no link; on change */
    VLQT_EVENT_LINK_CLICKED = 21, /* UTF-8 address of the clicked link (no terminator), one record per click */
    VLQT_EVENT_KEY = 22,   /* i32 key (Qt::Key), u32 modifiers (Qt::KeyboardModifiers), u32 flags (vlqt_key_record); one record per key event */
    VLQT_EVENT_FOCUS = 23, /* u8 0/1: the item (or an item inside it) has the keyboard focus of a focused window or scene; on change */
    /* u32 button (QPlatformDialogHelper::StandardButton, 0 = none: Escape or a press outside), u32 result (vlqt_dialog_result);
     * Dialog: one record per button click and per close by Qt; system dialogs: one record per close (MessageDialog: the clicked button,
     * the others 0) */
    VLQT_EVENT_DIALOG = 24,
    /* 25 reserved */
    /* u16 value type, u16 0, the value as in SET_QML_PROPERTIES; system dialogs: what the user picked, once per accepting close, before
     * its EVENT_DIALOG record. FileDialog + FolderDialog: LIST of STRING (local paths), ColorDialog: COLOR, FontDialog: FONT */
    VLQT_EVENT_DIALOG_SELECTION = 26,
    /* i32 slot, i32 row (-1 = pooled, -2 = the slot's delegate is gone); ListView and GridView: a delegate slot shows another row, one record
     * per slot that changed since the last poll (only the latest row) */
    VLQT_EVENT_VIEW_SLOT = 27,
    /* count x i32, the selected rows in ascending order (count = payload length / 4, 0 = none); ListView and GridView: after a user change of the
     * selection (tap, keys), one record per poll with the latest selection */
    VLQT_EVENT_VIEW_SELECTION = 28,
    /* i32 row; ListView and GridView: a tap without Ctrl or Shift or Enter on a row, one record per activation */
    VLQT_EVENT_VIEW_ACTIVATED = 29,
    /* u32 count; SWIPE_DELEGATE: the swipe to the left / right action completed (Qt: swipe opened), one record per poll with the number
     * since the last poll. The swipe position goes as EVENT_VALUE f32 -1..1 (negative = the right action shows). */
    VLQT_EVENT_LEFT_ACTION = 30,
    VLQT_EVENT_RIGHT_ACTION = 31,
    /* count x i32, the expanded items in ascending order, indices into the outline (count = payload length / 4, 0 = none); TreeView: after a
     * user change (a tap on the indicator, the keys), one record per poll with the latest state */
    VLQT_EVENT_VIEW_EXPANDED = 32,
    /* i32 slot, i32 column; TABLE_VIEW: the column the slot's delegate shows (-1 = pooled, -2 = gone), one record per slot that changed since
     * the last poll, in the same poll as the EVENT_VIEW_SLOT record of the row and before it */
    VLQT_EVENT_VIEW_SLOT_COLUMN = 33,
    /* i32 column; TABLE_VIEW: the user's tap or the Left and Right keys made another column current, one record per poll with the latest */
    VLQT_EVENT_VIEW_CURRENT_COLUMN = 34
};

/* SWIPE_BEHAVIOR */
enum vlqt_swipe_behavior {
    VLQT_SWIPE_BEHAVIOR_STAY_OPEN = 0,        /* the delegate stays open until CLOSE or until the user swipes back */
    VLQT_SWIPE_BEHAVIOR_CLOSE_AFTER_ACTION = 1 /* the delegate closes by itself right after the action event */
};

/* Flags of EVENT_WINDOW_GEOMETRY (u32 bit mask) */
enum vlqt_window_state {
    VLQT_WINDOW_STATE_MINIMIZED = 1,
    VLQT_WINDOW_STATE_MAXIMIZED = 2,
    VLQT_WINDOW_STATE_FULLSCREEN = 4,
    VLQT_WINDOW_STATE_VISIBLE = 8
};

/* Window modes: u32 bit mask of vlqt_window_set_mode (vlqt.h) */
enum vlqt_window_mode {
    VLQT_WINDOW_MODE_BORDERLESS = 1,
    VLQT_WINDOW_MODE_FULLSCREEN = 2
};

/* Spaces of VLQT_OP_SET_SPACE, the order of VL.Qt.Space (= VL.Skia CommonSpace). */
enum vlqt_space {
    VLQT_SPACE_NORMALIZED = 0,    /* origin at the centre */
    VLQT_SPACE_DIP = 1,           /* origin at the centre */
    VLQT_SPACE_DIP_TOP_LEFT = 2,  /* origin at the top left (the default) */
    VLQT_SPACE_PIXEL_TOP_LEFT = 3 /* origin at the top left */
};

/* Values of PROP_FILL_MODE (i32), the order of VL.Qt.Elements.FillMode. Video does not take TILE. */
enum vlqt_fill_mode {
    VLQT_FILL_MODE_STRETCH = 0, /* fills the size, the aspect ratio is not kept */
    VLQT_FILL_MODE_FIT = 1,     /* keeps the aspect ratio, fits inside the size */
    VLQT_FILL_MODE_CROP = 2,    /* keeps the aspect ratio, fills the size, the overflow is cut off */
    VLQT_FILL_MODE_TILE = 3     /* repeats the image at its natural size (Image only) */
};

/* Pointer events of vlqt_offscreen_send_pointer (vlqt.h, QtTexture input), not part of the command buffer. */
enum vlqt_pointer {
    VLQT_POINTER_PRESS = 1,
    VLQT_POINTER_MOVE = 2,
    VLQT_POINTER_RELEASE = 3,
    VLQT_POINTER_LEAVE = 4,  /* the pointer left the texture or its window (hover ends); x/y ignored */
    VLQT_POINTER_CANCEL = 5  /* touch/pen: the system cancelled the point (TouchCancel) */
};

/* Pointing devices of vlqt_offscreen_send_pointer. Pen is delivered as a stylus, as in a window on Windows. */
enum vlqt_pointer_device {
    VLQT_POINTER_DEVICE_MOUSE = 0,
    VLQT_POINTER_DEVICE_TOUCH = 1,
    VLQT_POINTER_DEVICE_PEN = 2
};

/* Key event types of vlqt_offscreen_send_key. */
enum vlqt_key_event {
    VLQT_KEY_EVENT_PRESS = 1,
    VLQT_KEY_EVENT_RELEASE = 2
};

/* Flags of an EVENT_KEY record (u32 bit mask); a press without flags is the first press of a key. */
enum vlqt_key_record {
    VLQT_KEY_RECORD_RELEASE = 1,     /* key release, else a press */
    VLQT_KEY_RECORD_AUTO_REPEAT = 2  /* a press or release the system repeats while the key is held */
};

/* Result of an EVENT_DIALOG record (u32). */
enum vlqt_dialog_result {
    VLQT_DIALOG_RESULT_NONE = 0,     /* the dialog stays open (Apply, Reset, Help, Discard) */
    VLQT_DIALOG_RESULT_ACCEPTED = 1, /* closed by a button of AcceptRole or YesRole (Ok, Save, Yes, Retry, Ignore) */
    VLQT_DIALOG_RESULT_REJECTED = 2  /* closed by a button of RejectRole or NoRole (Cancel, Close, No, Abort), Escape or a press outside */
};

/* Resource kinds of vlqt_res_create (int); 1 is VLQT_RESOURCE_KIND_TEST of vlqt_test.h */
enum vlqt_resource_kind {
    VLQT_RESOURCE_KIND_IMAGE = 2, /* image from a file or pixels (vlqt_image_load / vlqt_image_set_pixels), texture on the process device */
    VLQT_RESOURCE_KIND_SNAPSHOT = 3, /* CPU copy of an element (vlqt_snapshot_start / vlqt_snapshot_read), no texture */
    VLQT_RESOURCE_KIND_SHADER = 4, /* .qsb shader of one stage (vlqt_shader_load), for ShaderEffect */
    VLQT_RESOURCE_KIND_AUDIO_TAP = 5 /* sound of a Video as float samples (vlqt_audio_tap_init / vlqt_audio_tap_read) */
};

/* Resource states (u8 of RESOURCE_EVENT_STATE, return value of vlqt_res_wait). Released is never sent. */
enum vlqt_resource_state {
    VLQT_RESOURCE_STATE_PENDING = 1,
    VLQT_RESOURCE_STATE_DECODING = 2,
    VLQT_RESOURCE_STATE_UPLOADING = 3,
    VLQT_RESOURCE_STATE_READY = 4,
    VLQT_RESOURCE_STATE_FAILED = 5,
    VLQT_RESOURCE_STATE_RELEASED = 6
};

/* Event ids of the resource status queue (u16), vlqt_res_poll */
enum vlqt_resource_event {
    VLQT_RESOURCE_EVENT_STATE = 1, /* u8 state (vlqt_resource_state) */
    VLQT_RESOURCE_EVENT_ERROR = 2, /* UTF-8 text, before the STATE Failed */
    VLQT_RESOURCE_EVENT_INFO = 3, /* u32 width, u32 height, u32 format, u64 uploaded bytes */
    VLQT_RESOURCE_EVENT_WARNING = 4 /* UTF-8 text, at most one per resource */
};

/* Shader stages of vlqt_shader_load (int) */
enum vlqt_shader_stage {
    VLQT_SHADER_STAGE_VERTEX = 1,
    VLQT_SHADER_STAGE_FRAGMENT = 2
};

/* Flags of vlqt_image_load */
enum vlqt_image_load {
    VLQT_IMAGE_LOAD_MIPMAPS = 1, /* generate mipmaps after the upload (+33 % VRAM) */
    VLQT_IMAGE_LOAD_PREVIEW = 2  /* the worker also keeps a preview <= 256 px (vlqt_image_read_preview, editor tooltips) */
};

/* Upload path of an image, the upload argument of vlqt_image_load and vlqt_image_set_pixels */
enum vlqt_image_upload {
    VLQT_IMAGE_UPLOAD_AUTO = 0,        /* a file takes the worker path, pixels the main-thread path */
    VLQT_IMAGE_UPLOAD_MAIN_THREAD = 1, /* stripes within the frame budget through an offscreen frame of the upload QRhi */
    VLQT_IMAGE_UPLOAD_WORKER = 2       /* textures created in a worker, pixels copied through a staging texture (D3D11) */
};

/* Pixel formats of vlqt_image_set_pixels are the VL PixelFormat numbers (VL.Core PixelFormat.cs, append-only). Which are taken
 * and how they are converted, and the snapshot and audio tap resources: docs/contributing/protocol.md. */

/* Flags of vlqt_audio_tap_state.flags (vlqt.h). */
enum vlqt_audio_tap_flag {
    VLQT_AUDIO_TAP_ATTACHED = 1, /* a Video element (player) writes into the tap */
    VLQT_AUDIO_TAP_PLAYING = 2   /* that player is in PlayingState (buffers are expected) */
};

/* Limits of vlqt_audio_tap_init. */
#define VLQT_AUDIO_TAP_MAX_CHANNELS 8
#define VLQT_AUDIO_TAP_MIN_SAMPLE_RATE 8000
#define VLQT_AUDIO_TAP_MAX_SAMPLE_RATE 384000

#endif /* VLQT_PROTOCOL_H */