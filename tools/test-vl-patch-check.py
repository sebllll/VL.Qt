"""Regression test for tools/vl-patch-check.py and tools/vl_node_api.py.

Usage: python tools/test-vl-patch-check.py   (exit code 0 = ok)

Writes small fixture patches (UTF-8 with BOM, CRLF, like vvvv) to a temporary folder and runs the checker on them:
  - an IOBox on a create pin (VSync of Renderer) and a hidden Bounds written by Save Bounds: no finding;
  - a pass-through pad (Measured Size -> Size): no finding, untouched;
  - a slot pad (SlotId) in a class linked to a pin: no finding, untouched;
  - an IOBox on Interaction: error;
  - a hidden pin with a non-default value: error, --fix makes it visible without other byte changes;
  - a linked pin the node no longer has (renamed): error;
  - default-iobox hint, --accept into the baseline (reasons kept) and a stale entry;
  - QtTexture of VL.Qt.Stride (node-api.txt): pins in the catalog, no false missing-pin, IOBox on Interaction-like
    rules and hidden pins work like for the other nodes; the default run (no argument) includes VL.Qt.Stride/help/*.vl;
  - Video (VL.Audio) of VL.Qt.Audio (node-api.txt): pins in the catalog (also with the name in parentheses),
    a hidden Audio Offset with a non-default value is an error; the default run includes VL.Qt.Audio/help/*.vl;
  - the rules from the review of the widget help patches (815193db): hidden-required (hint, --strict, --fix),
    unknown-pin, shared-channel-iobox and comment-iobox (errors), bool-channel-iobox, stretched-node, iobox-offset (pins as vvvv draws them), title-width, unshown-value.
"""
import json, os, subprocess, sys, tempfile

TOOLS = os.path.dirname(os.path.abspath(__file__))
CHECK = os.path.join(TOOLS, 'vl-patch-check.py')
sys.path.insert(0, TOOLS)
import vl_node_api as pc  # noqa: E402
import importlib.util  # noqa: E402

_spec = importlib.util.spec_from_file_location('vl_patch_check', CHECK)
checker = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(checker)

FAILED = []


def expect(cond, msg):
    if not cond:
        FAILED.append(msg)
    print(('ok   ' if cond else 'FAIL ') + msg)


def node(nid, name, category, pins, width=45):
    """A VL.Qt node; the width 45 is not more than any node needs by itself, so stretched-node stays quiet."""
    pin_xml = ''.join(f'\n        <Pin Id="{pid}" Name="{pname}" Kind="{kind}"{extra} />' for pid, pname, kind, extra in pins)
    return f'''
      <Node Bounds="100,100,{width},19" Id="{nid}">
        <p:NodeReference LastCategoryFullName="{category}" LastDependency="VL.Qt.dll">
          <Choice Kind="NodeFlag" Name="Node" Fixed="true" />
          <Choice Kind="ProcessAppFlag" Name="{name}" />
        </p:NodeReference>
        <Pin Id="{nid}ctx" Name="Node Context" Kind="InputPin" IsHidden="true" />{pin_xml}
      </Node>'''


def pad(pid, value=None, comment='Pad', extra='', at=None):
    """An IOBox; without `at` (x, y) it has no Bounds, so the geometry rules skip it (fixtures about pins and values)."""
    v = f' Value="{value}"' if value is not None else ''
    b = f' Bounds="{at[0]},{at[1]},35,15"' if at else ''
    return f'\n      <Pad Id="{pid}" Comment="{comment}"{b} ShowValueBox="true" isIOBox="true"{v}{extra} />'


def document(canvas, links, inner=''):
    link_xml = ''.join(f'\n    <Link Id="L{i}" Ids="{a},{b}" />' for i, (a, b) in enumerate(links))
    text = f'''<?xml version="1.0" encoding="utf-8"?>
<Document xmlns:p="property" xmlns:r="reflection" Id="Doc" LanguageVersion="2025.7.0" Version="0.128">
  <Patch Id="Root">
    <Canvas Id="Canvas" DefaultCategory="Main" CanvasType="FullCategory">{canvas}{inner}
    </Canvas>{link_xml}
  </Patch>
</Document>
'''
    return b'\xef\xbb\xbf' + text.replace('\n', '\r\n').encode('utf-8')


def run(*args):
    p = subprocess.run([sys.executable, CHECK, *args], capture_output=True, text=True, encoding='utf-8')
    return p.returncode, p.stdout + p.stderr


def lines_with(out, *words):
    return [line for line in out.splitlines() if all(w in line for w in words)]


def test_catalog():
    catalog = pc.load_catalog()
    renderer = catalog['Renderer']
    vsync = pc.find_pin(renderer, 'VSync')
    expect(vsync is not None and vsync['create'] and vsync['optional'] and vsync['default'] == 'True',
           'catalog: VSync is an optional create pin of Renderer, default True')
    expect(('Renderer', 'Bounds') in checker.WRITTEN_BY_NODE and pc.find_pin(renderer, 'Bounds') is not None,
           'catalog: Renderer Bounds is a pin the node writes itself')
    expect(pc.find_pin(renderer, 'Node Context') is None, 'catalog: the hidden NodeContext is skipped')
    rect = catalog['Rectangle']
    expect('Interaction' in checker.FORBIDDEN_IOBOX and pc.find_pin(rect, 'Interaction')['direction'] == 'in',
           'catalog: Interaction is a forbidden-IOBox input pin')
    expect(pc.find_pin(rect, 'Anchor')['default'] == 'TopLeft', 'catalog: Anchor enum default')
    expect(pc.find_pin(rect, 'Output')['direction'] == 'out', 'catalog: return pin Output')
    expect(pc.find_pin(catalog['Column'], 'Input 3')['group'], 'catalog: Input 3 belongs to the pin group Input')
    expect('Column (Spectral)' in catalog, 'catalog: node names with parentheses')
    expect(pc.title_case('vSync') == 'V Sync' and pc.title_case('strokeColor') == 'Stroke Color', 'catalog: title case')
    expect(pc.is_default('0.5f', dict(default='0.5', type='float')) and pc.is_default(None, dict(default='0, 0', type='Vector2')),
           'catalog: value comparison')


def test_stride_catalog():
    catalog = pc.load_catalog()
    tex = catalog.get('QtTexture')
    expect(tex is not None and tex['category'] == 'Stride.Textures.Source' and tex['csharp'] == 'VL.Qt.Stride.QtTextureNode',
           'stride: QtTexture is read from VL.Qt.Stride, category Stride.Textures.Source')
    if tex is None:
        return
    expect(pc.find_pin(tex, 'Size')['default'] == '1920, 1080', 'stride: Size default')
    expect(pc.find_pin(tex, 'Format')['default'] == 'B8G8R8A8_UNorm_SRgb', 'stride: Format default')
    expect(pc.find_pin(tex, 'Enabled')['default'] == 'True' and pc.find_pin(tex, 'Debug')['optional'],
           'stride: Enabled default and optional Debug')
    expect(pc.find_pin(tex, 'Output')['direction'] == 'out' and pc.find_pin(tex, 'Error') is None and pc.find_pin(tex, 'Perf') is None,
           'stride: Output is the only out pin (Error and Perf are gone)')
    expect(pc.find_pin(tex, 'Node Context') is None, 'stride: the hidden NodeContext is skipped')


def test_stride_patch(tmp):
    canvas = (node('T', 'QtTexture', 'Stride.Textures.Source', [('TInput', 'Input', 'InputPin', ''), ('TSize', 'Size', 'InputPin', ''),
                                                                ('TFormat', 'Format', 'InputPin', ''), ('TEnabled', 'Enabled', 'InputPin', ' IsHidden="true"'),
                                                                ('TOutput', 'Output', 'OutputPin', '')])
              + pad('PSize', '1280, 720', 'Size') + pad('PFormat', 'B8G8R8A8_UNorm_SRgb', 'Format') + pad('POut', None, 'Output'))
    links = [('PSize', 'TSize'), ('PFormat', 'TFormat'), ('TOutput', 'POut')]
    path = os.path.join(tmp, 'stride.vl')
    open(path, 'wb').write(document(canvas, links))
    code, out = run(path, f'--baseline={os.path.join(tmp, "base.json")}')
    expect(code == 0 and not lines_with(out, 'missing-pin') and not lines_with(out, 'PSize'),
           'stride: QtTexture pins give no false missing-pin, a non-default Size IOBox is fine')
    expect(len(lines_with(out, 'hint default-iobox', 'QtTexture.Format', 'PFormat')) == 1,
           'stride: IOBox at the default Format is a hint')
    renamed = document(canvas.replace('Name="Size"', 'Name="Texture Size"'), links)
    open(path, 'wb').write(renamed)
    code, out = run(path, f'--baseline={os.path.join(tmp, "base.json")}')
    expect(code == 1 and len(lines_with(out, 'error missing-pin', 'QtTexture.Texture Size', 'TSize')) == 1,
           'stride: a link to a pin QtTexture does not have is an error')


def test_audio_catalog():
    video = pc.load_catalog().get('Video (VL.Audio)')
    expect(video is not None and video['category'] == 'Qt.Elements' and video['csharp'] == 'VL.Qt.Audio.VideoAudioNode',
           'audio: Video (VL.Audio) is read from VL.Qt.Audio, category Qt.Elements')
    if video is None:
        return
    offset = pc.find_pin(video, 'Audio Offset')
    expect(offset['direction'] == 'in' and offset['optional'] and offset['default'] == '0', 'audio: Audio Offset is an optional input, default 0')
    expect(pc.find_pin(video, 'Audio')['direction'] == 'out' and not pc.find_pin(video, 'Audio')['optional'], 'audio: Audio is an output')
    expect(pc.find_pin(video, 'Sync Error')['direction'] == 'out' and pc.find_pin(video, 'Sync Error')['optional'], 'audio: Sync Error is an optional output')
    expect(pc.find_pin(video, 'Output') is not None and pc.find_pin(video, 'Node Context') is None, 'audio: return pin Output, hidden NodeContext skipped')


def test_audio_patch(tmp):
    canvas = (node('A', 'Video (VL.Audio)', 'Qt.Elements', [('AOffset', 'Audio Offset', 'InputPin', ' DefaultValue="12" IsHidden="true"'),
                                                          ('AVolume', 'Volume', 'InputPin', ''), ('AAudio', 'Audio', 'OutputPin', '')])
              + pad('PVolume', '0.5', 'Volume'))
    path = os.path.join(tmp, 'audio.vl')
    open(path, 'wb').write(document(canvas, [('PVolume', 'AVolume')]))
    code, out = run(path, f'--baseline={os.path.join(tmp, "base.json")}')
    expect(code == 1 and len(lines_with(out, 'error hidden-non-default', 'Video (VL.Audio).Audio Offset', 'AOffset')) == 1,
           'audio: a hidden Audio Offset with a value is an error')
    expect(not lines_with(out, 'missing-pin') and not lines_with(out, 'PVolume'), 'audio: Volume IOBox with a non-default value is fine, no false missing-pin')


# Two nodes named ArcTo in one category (overloads) and one single node, as lines of node-api.txt (sorted by type).
ARC_TO_API = """VL.Qt | Test.ArcToOvalNode | attr ProcessNode(Name = "ArcTo", Category = "Qt.Paths")
VL.Qt | Test.ArcToOvalNode | ctor | pin Node Context | in VL.Core.NodeContext | (nodeContext)
VL.Qt | Test.ArcToOvalNode | method Update | pin Input | in VL.Qt.Paths.QtPath | (input)
VL.Qt | Test.ArcToOvalNode | method Update | pin Large Arc | in bool | (largeArc)
VL.Qt | Test.ArcToOvalNode | method Update | pin Output | out VL.Qt.Paths.QtPath | Pin(Name = "Output") | (return)
VL.Qt | Test.ArcToOvalNode | method Update | pin Rx | in float = 10 | (rx)
VL.Qt | Test.ArcToOvalNode | method Update | pin Ry | in float = 10 | (ry)
VL.Qt | Test.ArcToOvalNode | method Update | pin Target | in Stride.Core.Mathematics.Vector2 | (target)
VL.Qt | Test.ArcToTangentNode | attr ProcessNode(Name = "ArcTo", Category = "Qt.Paths")
VL.Qt | Test.ArcToTangentNode | ctor | pin Node Context | in VL.Core.NodeContext | Pin(Visibility = PinVisibility.Hidden) | (nodeContext)
VL.Qt | Test.ArcToTangentNode | method Update | pin Input | in VL.Qt.Paths.QtPath | (input)
VL.Qt | Test.ArcToTangentNode | method Update | pin Output | out VL.Qt.Paths.QtPath | Pin(Name = "Output") | (return)
VL.Qt | Test.ArcToTangentNode | method Update | pin Radius | in float = 10 | (radius)
VL.Qt | Test.ArcToTangentNode | method Update | pin Target | in Stride.Core.Mathematics.Vector2 | (target)
VL.Qt | Test.ArcToTangentNode | method Update | pin Through | in Stride.Core.Mathematics.Vector2 | (through)
VL.Qt | Test.OtherNode | attr ProcessNode(Name = "Other", Category = "Qt.Paths")
VL.Qt | Test.OtherNode | method Update | pin Input | in VL.Qt.Paths.QtPath | (input)
VL.Qt | Test.OtherNode | method Update | pin Length | in float = 1 | (length)
"""


def test_overloads(tmp):
    api_file = os.path.join(tmp, 'overloads-api.txt')
    open(api_file, 'w', encoding='utf-8').write(ARC_TO_API)
    catalog = pc.load_catalog(api_file)
    arc = catalog['ArcTo']
    forms = pc.all_forms(arc)
    expect(len(forms) == 2 and len(pc.all_forms(catalog['Other'])) == 1, 'overloads: two nodes of the same name are both kept, others stay single')
    expect([f['csharp'] for f in forms] == ['Test.ArcToOvalNode', 'Test.ArcToTangentNode'], 'overloads: the forms keep their order')
    expect(pc.resolve_overload(catalog['Other'], ['Input', 'Bogus']) is catalog['Other'], 'overloads: a single node is returned as it is')
    expect(pc.resolve_overload(arc, ['Input', 'Rx', 'Ry'])['csharp'] == 'Test.ArcToOvalNode', 'overloads: most matching pin names wins')
    tie = pc.resolve_overload(arc, ['Input', 'Radius', 'Rx'])
    expect(all(pc.find_pin(tie, n) is not None for n in ('Radius', 'Rx', 'Large Arc', 'Through', 'Output')), 'overloads: a tie gives the union of the pins')

    def missing(pin_names):
        pins = [(f'A{i}', n, 'OutputPin' if n == 'Output' else 'InputPin', '') for i, n in enumerate(pin_names)]
        canvas = node('A', 'ArcTo', 'Qt.Paths', pins) + pad('PIn', None, 'In')
        links = [('PIn', f'A{i}') for i, n in enumerate(pin_names) if n != 'Output']
        findings, _ = checker.check_patch(document(canvas, links), catalog)
        return sorted(f.pin for f in findings if f.rule == 'missing-pin')

    expect(missing(['Input', 'Rx', 'Ry', 'Large Arc', 'Output']) == [], 'overloads: pins of the second form give no missing-pin')
    expect(missing(['Input', 'Through', 'Radius', 'Output']) == [], 'overloads: pins of the first form give no missing-pin')
    expect(missing(['Input', 'Rx', 'Ry', 'Bogus']) == ['Bogus'], 'overloads: a wrong pin is a missing-pin')
    expect(missing(['Input', 'Radius', 'Rx', 'Bogus']) == ['Bogus'], 'overloads: a tie reports only pins no form has')
    expect(missing(['Input', 'Radius', 'Rx']) == [], 'overloads: a tie gives no false missing-pin')


def test_default_run():
    code, out = run()
    expect(code == 0, 'default run: exit code 0')
    n = len(checker.expand([]))
    expect('VL.Qt.Stride/help/*.vl' in checker.DEFAULT_PATCHES and f'{n} patch(es)' in out,
           f'default run: VL.Qt.Stride/help/*.vl is one of the default patterns ({n} patches checked)')
    expect('VL.Qt.Audio/help/*.vl' in checker.DEFAULT_PATCHES and any('VL.Qt.Audio' in f for f in checker.expand([])),
           'default run: VL.Qt.Audio/help/*.vl is one of the default patterns and finds its patch')


def test_clean(tmp):
    canvas = (node('R', 'Renderer', 'Qt', [('RBounds', 'Bounds', 'InputPin', ' DefaultValue="10, 20, 300, 200" IsHidden="true"'),
                                           ('RVSync', 'VSync', 'InputPin', ''), ('RIn', 'Input', 'InputPin', '')])
              + pad('PVSync', 'False', 'VSync')
              + node('T', 'Text', 'Qt.Elements', [('TMeasured', 'Measured Size', 'OutputPin', ''), ('TOut', 'Output', 'OutputPin', '')])
              + node('Q', 'Rectangle', 'Qt.Elements', [('QSize', 'Size', 'InputPin', ''), ('QDebug', 'Debug', 'InputPin', ''),
                                                       ('QOut', 'Output', 'OutputPin', '')])
              + pad('PMeasured', None, 'Measured Size'))
    inner = '\n      <Pad Id="PSlot" SlotId="Slot1" Bounds="20,20" />'
    links = [('PVSync', 'RVSync'), ('TMeasured', 'PMeasured'), ('PMeasured', 'QSize'), ('PSlot', 'QDebug'), ('QOut', 'RIn')]
    path = os.path.join(tmp, 'clean.vl')
    raw = document(canvas, links, inner)
    open(path, 'wb').write(raw)
    code, out = run(path, f'--baseline={os.path.join(tmp, "base.json")}')
    expect(code == 0 and '0 error(s), 0 hint(s)' in out, 'clean: VSync create-pin IOBox, Save Bounds, pass-through and slot pad give no finding')
    code, out = run(path, '--fix', f'--baseline={os.path.join(tmp, "base.json")}')
    expect(open(path, 'rb').read() == raw, 'clean: --fix leaves pass-through pad and slot pad untouched')


def error_patch():
    canvas = (node('Q', 'Rectangle', 'Qt.Elements', [('QInter', 'Interaction', 'InputPin', ''),
                                                     ('QRadius', 'Radius', 'InputPin', ' DefaultValue="0.1" IsHidden="true"'),
                                                     ('QStroke', 'Stroke Width', 'InputPin', ' DefaultValue="0" IsHidden="true"'),
                                                     ('QFill', 'Fill', 'InputPin', ''), ('QOut', 'Output', 'OutputPin', '')])
              + pad('PInter', None, 'Interaction') + pad('PFill', '1, 0, 0, 1', 'Fill'))
    return document(canvas, [('PInter', 'QInter'), ('PFill', 'QFill')])


def test_errors(tmp):
    path = os.path.join(tmp, 'errors.vl')
    raw = error_patch()
    open(path, 'wb').write(raw)
    base = f'--baseline={os.path.join(tmp, "base.json")}'
    code, out = run(path, base)
    expect(code == 1, 'errors: exit code 1')
    expect(len(lines_with(out, 'error forbidden-iobox', 'Rectangle.Interaction', 'PInter')) == 1, 'errors: IOBox on Interaction')
    expect(len(lines_with(out, 'error hidden-non-default', 'Rectangle.Radius', 'QRadius')) == 1, 'errors: hidden Radius 0.1')
    expect(not lines_with(out, 'QStroke'), 'errors: hidden pin with its default value is fine')
    expect(len(lines_with(out, 'error missing-pin', 'Rectangle.Fill', 'QFill')) == 1, 'errors: renamed pin Fill')
    expect(open(path, 'rb').read() == raw, 'errors: without --fix no file changes')
    code, out = run(path, '--fix', base)
    after = open(path, 'rb').read()
    expected = raw.replace(b'Name="Radius" Kind="InputPin" DefaultValue="0.1" IsHidden="true"',
                           b'Name="Radius" Kind="InputPin" DefaultValue="0.1"')
    expect(after == expected and after != raw, '--fix: makes Radius visible, no other byte changes')
    expect(len(lines_with(out, 'fixed hidden-non-default', 'QRadius')) == 1 and code == 1,
           '--fix: reports fixed, the other errors stay')
    code, out = run(path, base)
    expect(not lines_with(out, 'hidden-non-default'), '--fix: second run finds no hidden pin')


def test_baseline(tmp):
    def patch(with_pad):
        canvas = node('Q', 'Rectangle', 'Qt.Elements', [('QAnchor', 'Anchor', 'InputPin', ''), ('QSize', 'Size', 'InputPin', '')])
        canvas += pad('PSize', '2, 1', 'Size')
        links = [('PSize', 'QSize')]
        if with_pad:
            canvas += pad('PAnchor', 'TopLeft', 'Anchor')
            links.append(('PAnchor', 'QAnchor'))
        return document(canvas, links)
    path = os.path.join(tmp, 'baseline.vl')
    basefile = os.path.join(tmp, 'padlint.json')
    base = f'--baseline={basefile}'
    open(path, 'wb').write(patch(True))
    code, out = run(path, base)
    expect(code == 0 and len(lines_with(out, 'hint default-iobox', 'Rectangle.Anchor', 'PAnchor')) == 1,
           'baseline: default-iobox is a hint, exit code 0')
    expect(not lines_with(out, 'PSize'), 'baseline: an IOBox with a non-default value is fine')
    code, out = run('--accept', path, base, '--reason=shows the pin')
    entries = json.load(open(basefile, encoding='utf-8'))['entries']
    expect(code == 0 and entries == [dict(patch='baseline.vl', id='PAnchor', rule='default-iobox', reason='shows the pin')],
           '--accept: adds the finding with patch, Id, rule, reason')
    code, out = run(path, base)
    expect(code == 0 and not lines_with(out, 'PAnchor'), 'baseline: accepted finding is not reported')
    data = json.load(open(basefile, encoding='utf-8'))
    data['entries'][0]['reason'] = 'edited by hand'
    json.dump(data, open(basefile, 'w', encoding='utf-8'))
    run('--accept', path, base)
    entries = json.load(open(basefile, encoding='utf-8'))['entries']
    expect(entries[0]['reason'] == 'edited by hand', '--accept: keeps existing reasons')
    open(path, 'wb').write(patch(False))
    code, out = run(path, base)
    expect(code == 1 and len(lines_with(out, 'error stale-baseline', 'PAnchor', 'no longer exists')) == 1,
           'baseline: entry of a removed element is reported as stale')


def comment(cid, text, size, x=85, y=16, w=400, h=52):
    """A comment pad as vvvv writes it (CRLF in the text as &#xD;&#xA;)."""
    value = text.replace('\n', '&#xD;&#xA;')
    return (f'\n      <Pad Id="{cid}" Bounds="{x},{y},{w},{h}" ShowValueBox="true" isIOBox="true" Value="{value}">'
            f'\n        <p:ValueBoxSettings>\n          <p:fontsize p:Type="Int32">{size}</p:fontsize>'
            f'\n          <p:stringtype p:Assembly="VL.Core" p:Type="VL.Core.StringType">Comment</p:stringtype>'
            f'\n        </p:ValueBoxSettings>\n      </Pad>')


def findings(raw, rule):
    found, _ = checker.check_patch(raw, pc.load_catalog())
    return [f for f in found if f.rule == rule]


def test_hidden_required(tmp):
    # Rectangle: Transform is not optional, Debug is; CheckBox: Value is an output that is not optional.
    canvas = (node('Q', 'Rectangle', 'Qt.Elements', [('QSize', 'Size', 'InputPin', ''), ('QTransform', 'Transform', 'InputPin', ' IsHidden="true"'),
                                                     ('QDebug', 'Debug', 'InputPin', ' IsHidden="true"'), ('QOut', 'Output', 'OutputPin', '')])
              + node('C', 'CheckBox', 'Qt.Widgets', [('CValue', 'Value', 'OutputPin', ' IsHidden="true"'), ('COut', 'Output', 'OutputPin', '')]))
    raw = document(canvas, [])
    hidden = sorted(f.id for f in findings(raw, 'hidden-required'))
    expect(hidden == ['CValue', 'QTransform'], 'hidden-required: hidden Transform and Value outputs, not the optional Debug')
    path = os.path.join(tmp, 'hidden.vl')
    open(path, 'wb').write(raw)
    base = f'--baseline={os.path.join(tmp, "base.json")}'
    code, out = run(path, base)
    expect(code == 0 and len(lines_with(out, 'hint hidden-required', 'Rectangle.Transform')) == 1, 'hidden-required: a hint, exit code 0')
    code, out = run(path, base, '--strict')
    expect(code == 1 and '(--strict: hints fail)' in out, '--strict: hints give exit code 1')
    run(path, base, '--fix')
    after = open(path, 'rb').read()
    expected = raw.replace(b'Name="Transform" Kind="InputPin" IsHidden="true"', b'Name="Transform" Kind="InputPin"') \
                  .replace(b'Name="Value" Kind="OutputPin" IsHidden="true"', b'Name="Value" Kind="OutputPin"')
    expect(after == expected, '--fix: makes the required pins visible, the optional Debug stays hidden')


def test_unknown_pin():
    canvas = (node('R', 'Renderer', 'Qt', [('RIn', 'Input', 'InputPin', ''), ('RErr', 'Error', 'OutputPin', ' IsHidden="true"')])
              + node('Q', 'Rectangle', 'Qt.Elements', [('QOut', 'Output', 'OutputPin', '')]))
    found = findings(document(canvas, [('QOut', 'RIn')]), 'unknown-pin')
    expect([f.id for f in found] == ['RErr'], 'unknown-pin: a pin without link the node no longer has (Renderer Error)')
    column = node('K', 'Column', 'Qt.Layout', [('KIn', 'Input', 'InputPin', ''), ('KIn3', 'Input 3', 'InputPin', '')])
    expect(findings(document(column, []), 'unknown-pin') == [], 'unknown-pin: a pin of a pin group (Input 3) is known')


def test_shared_channel():
    popup = node('U', 'Popup', 'Qt.Widgets', [('UOpen', 'Open', 'InputPin', ''), ('UModal', 'Modal', 'InputPin', '')])
    check = node('C', 'CheckBox', 'Qt.Widgets', [('CChannel', 'Channel', 'InputPin', '')])
    raw = document(popup + check + pad('POpen', 'False', 'Open'), [('POpen', 'UOpen'), ('POpen', 'CChannel')])
    found = findings(raw, 'shared-channel-iobox')
    expect(len(found) == 1 and found[0].id == 'POpen' and found[0].level == 'error',
           'shared-channel-iobox: one IOBox into Popup Open and CheckBox Channel is an error')
    raw = document(popup + check + pad('POpen', 'False', 'Open') + pad('PModal', 'True', 'Modal'),
                   [('POpen', 'UOpen'), ('PModal', 'UModal'), ('PModal', 'CChannel')])
    expect(findings(raw, 'shared-channel-iobox') == [], 'shared-channel-iobox: one channel pin per IOBox, or a value pin, is fine')
    channel = node('H', 'Channel', 'Reactive', [('HOut', 'Output', 'StateOutputPin', '')])
    raw = document(popup + check + channel, [('HOut', 'UOpen'), ('HOut', 'CChannel')])
    expect(findings(raw, 'shared-channel-iobox') == [], 'shared-channel-iobox: a Channel node into both pins is fine')


def test_bool_channel():
    popup = node('U', 'Popup', 'Qt.Widgets', [('UOpen', 'Open', 'InputPin', '')])
    combo = node('B', 'ComboBox', 'Qt.Widgets', [('BChannel', 'Channel', 'InputPin', '')])
    raw = document(popup + combo + pad('POpen', 'False', 'Open') + pad('PIndex', '1', 'Channel'), [('POpen', 'UOpen'), ('PIndex', 'BChannel')])
    found = findings(raw, 'bool-channel-iobox')
    expect([f.id for f in found] == ['POpen'] and found[0].level == 'hint',
           'bool-channel-iobox: a Boolean IOBox on Open is a hint, an Integer IOBox on a ComboBox Channel is not')


def test_comment_iobox():
    area = node('A', 'TextArea', 'Qt.Widgets', [('AValue', 'Value', 'OutputPin', '')])
    linked = comment('CV', 'text', 9, x=100, y=200, w=120, h=60)
    alone = comment('CA', 'A note', 9, x=300, y=200)
    found = findings(document(area + linked + alone, [('AValue', 'CV')]), 'comment-iobox')
    expect([f.id for f in found] == ['CV'] and found[0].level == 'error', 'comment-iobox: a comment IOBox on an output is an error, a lone comment is fine')


def test_stretched_node():
    def stretched(name, category, pins, width):
        canvas = node('N', name, category, pins, width)
        return [f.id for f in findings(document(canvas, []), 'stretched-node')]

    area = [('ASize', 'Size', 'InputPin', ''), ('AOut', 'Output', 'OutputPin', '')]
    expect(stretched('TextArea', 'Qt.Widgets', area, 265) == ['N'], 'stretched-node: a TextArea of width 265 is stretched')
    expect(stretched('TextArea', 'Qt.Widgets', area, 65) == [], 'stretched-node: its natural width is fine')
    row = [('RIn', 'Input', 'InputPin', ''), ('RIn2', 'Input 2', 'InputPin', '')]
    expect(stretched('Row', 'Qt.Layout', row, 905) == [], 'stretched-node: a collecting node (pin group) may be stretched')


def test_iobox_offset():
    # Visible inputs of the Rectangle: Size, Transform (hidden but required), Fill Color -> x 102, 142, 182 at width 85
    # (wider than the pins, 45, and the name, about 60, need).
    pins = [('QSize', 'Size', 'InputPin', ''), ('QTransform', 'Transform', 'InputPin', ' IsHidden="true"'),
            ('QAnchor', 'Anchor', 'InputPin', ' IsHidden="true"'), ('QFill', 'Fill Color', 'InputPin', ''),
            ('QOut', 'Output', 'OutputPin', ''), ('QScene', 'Scene Bounds', 'OutputPin', '')]

    def offsets(pads, links, width=85):
        canvas = node('Q', 'Rectangle', 'Qt.Elements', pins, width)
        raw = document(canvas + pads, links)
        return sorted(f.id for f in findings(raw, 'iobox-offset'))

    aligned = pad('PSize', '1, 1', 'Size', at=(102, 40)) + pad('PFill', '1, 0, 0, 1', 'Fill', at=(182, 70))
    expect(offsets(aligned, [('PSize', 'QSize'), ('PFill', 'QFill')]) == [], 'iobox-offset: IOBoxes on their pins are fine')
    narrow = pad('PSize', '1, 1', 'Size', at=(102, 40)) + pad('PFill', '1, 0, 0, 1', 'Fill', at=(142, 70))
    expect(offsets(narrow, [('PSize', 'QSize'), ('PFill', 'QFill')]) == ['PFill'],
           'iobox-offset: an IOBox laid out as if the required Transform were hidden is off')
    # A stretched node spreads its pins: width 205 -> inputs at 102, 202, 302; outputs at 102, 302.
    stretched = pad('PFill', '1, 0, 0, 1', 'Fill', at=(302, 70)) + pad('PScene', None, 'Scene', at=(302, 140))
    expect(offsets(stretched, [('PFill', 'QFill'), ('QScene', 'PScene')], width=205) == [],
           'iobox-offset: pins spread over a stretched node, inputs and outputs')
    bent = pad('PFill', '1, 0, 0, 1', 'Fill', at=(500, 70))
    canvas = node('Q', 'Rectangle', 'Qt.Elements', pins, 85) + bent
    raw = document(canvas, []).replace(b'</Canvas>', b'</Canvas>\r\n    <Link Id="LB" Ids="PFill,CP1,QFill" />')
    expect(findings(raw, 'iobox-offset') == [], 'iobox-offset: a link with control points is not checked')


def test_title_width():
    short = comment('T1', 'How To Ask with a Dialog', 25, w=380)
    wide = comment('T2', 'How To Ask with a Dialog', 25, w=544)
    text = comment('T3', 'A long comment in font size 9 that wraps in its box, which is fine', 9, w=100, h=80)
    found = findings(document(short + wide + text, []), 'title-width')
    expect([f.id for f in found] == ['T1'], 'title-width: a title box narrower than its text (380 for 24 characters), not a wrapping text')


def test_unshown_value():
    features = comment('F', 'Popup [Qt]\n- Open: channel with the open state\n- Modal dims the window', 9, y=85, w=830, h=84)
    popup = node('U', 'Popup', 'Qt.Widgets', [('UOpen', 'Open', 'InputPin', ''), ('UModal', 'Modal', 'InputPin', ' DefaultValue="True"'),
                                              ('UPolicy', 'Close Policy', 'InputPin', ' DefaultValue="None"')])
    other = node('C', 'CheckBox', 'Qt.Widgets', [('CEnabled', 'Enabled', 'InputPin', ' DefaultValue="False"')])
    found = findings(document(features + popup + other, []), 'unshown-value')
    expect([f.id for f in found] == ['UModal'],
           'unshown-value: Modal of the presented Popup is named in the features but sits in the pin; not Close Policy (not named), not CheckBox (not presented)')
    shown = popup.replace(' DefaultValue="True"', '') + pad('PModal', 'True', 'Modal')
    expect(findings(document(features + shown, [('PModal', 'UModal')]), 'unshown-value') == [], 'unshown-value: Modal shown by an IOBox is fine')
    expect(findings(document(popup, []), 'unshown-value') == [], 'unshown-value: no features comment, no finding')
    in_place = popup.replace(' DefaultValue="True" />',
                             ' DefaultValue="True">\n          <p:ShowValueInPlace p:Type="Boolean">true</p:ShowValueInPlace>\n        </Pin>')
    expect(findings(document(features + in_place, []), 'unshown-value') == [], 'unshown-value: Modal shown in the patch ("Show in patch") is fine')


def main():
    test_catalog()
    test_stride_catalog()
    test_audio_catalog()
    test_default_run()
    test_unknown_pin()
    test_shared_channel()
    test_bool_channel()
    test_comment_iobox()
    test_stretched_node()
    test_iobox_offset()
    test_title_width()
    test_unshown_value()
    with tempfile.TemporaryDirectory() as tmp:
        test_hidden_required(tmp)
        test_overloads(tmp)
        test_clean(tmp)
        test_errors(tmp)
        test_baseline(tmp)
        test_stride_patch(tmp)
        test_audio_patch(tmp)
    print(f'{len(FAILED)} failed' if FAILED else 'all passed')
    return 1 if FAILED else 0


if __name__ == '__main__':
    sys.exit(main())
