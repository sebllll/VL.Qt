"""Read-only checker for the VL.Qt nodes in vvvv patches (.vl).

Usage:
  python tools/vl-patch-check.py [<patch.vl|glob> ...]    check (default: help/Qt/*.vl, help/*.vl,
                                                          VL.Qt.Stride/help/*.vl, its manual checks and VL.Qt.Audio/help/*.vl)
  python tools/vl-patch-check.py --strict <patch.vl> ...   hints count as errors: for a patch written or rearranged
                                                          outside vvvv (accept intended ones into the baseline)
  python tools/vl-patch-check.py --fix <patch.vl> ...      also make hidden pins visible (hidden-non-default, hidden-required)
  python tools/vl-patch-check.py --accept [--reason=TEXT] <patch.vl> ...   put the current findings into the baseline
Options: --baseline=<file> (default help/.padlint.json), --quiet (no summary line).

It never moves or deletes anything. The pins of the nodes come from the node-API snapshot (src/VL.Qt.Tests/Api/node-api.txt, tools/vl_node_api.py).

Errors (exit code 1):
  hidden-non-default  a pin is hidden (IsHidden="true") but holds a value that differs from its default (a DefaultValue
                      on the pin or a link). Not for pins the node writes itself (Bounds of Renderer, Save Bounds).
                      --fix makes the pins of both hidden-* rules visible; that is the only change --fix makes.
  forbidden-iobox     an IOBox is linked to a pin that must not have one (Interaction: the element becomes opaque to input).
  missing-pin         a link points to a pin the node no longer has (renamed or removed in C#).
  shared-channel-iobox  one IOBox is linked to two or more channel pins (Open, Current Index, Channel, ...). Every pin
                      makes a channel of its own from the value, so the elements do not share their state: use a
                      Channel node and link its Output to the pins.
  comment-iobox       a comment IOBox (StringType Comment) is linked to a pin. An IOBox that shows or sets a value is a
                      plain IOBox (a String IOBox for text), a comment stands alone.
  stale-baseline      a baseline entry whose element no longer exists or that no longer matches a finding.
Hints (exit code stays 0, 1 with --strict):
  default-iobox       an input IOBox holds the pin's default value (sometimes intended in help patches: accept it).
  hidden-required     a pin that is not optional is hidden (only optional pins are hidden in help patches). After the
                      review in vvvv (815193db) none of 290 such pins was hidden any more, also in patches where only
                      IOBoxes moved: the node is wider than the layout around it assumed. A hint because older patches
                      still have it.
  bool-channel-iobox  a Boolean IOBox on a channel pin (Open, Visible, Channel of a CheckBox): link a Channel node
                      instead, the IOBox on its Value pin, so the patch can read and set the state.
  stretched-node      a node (not a collecting one with a pin group) is stored more than 30 wider than it needs by itself:
                      write no width of your own, vvvv sizes the node.
  unknown-pin         the node has a pin without a link that it no longer has (copied from an old patch); vvvv drops it.
  iobox-offset        an IOBox does not stand at the x of its pin (more than 8 off). The pins are computed like vvvv
                      draws them: the visible pins of a row in the order of the file, the first 2 right of the node's
                      edge, the others spread over the width; the width is the stored one (only a lower bound: vvvv
                      draws a node at least as wide as its pins, 20 per pin, and its name need).
  title-width         a title comment (font size 20 or more) is narrower than its text: vvvv cuts the title off.
  unshown-value       a pin of a node the features comment presents (its first line, `Dialog [Qt]`) is named in the
                      features, but its value sits in the pin (DefaultValue) and is neither in an IOBox nor shown in
                      the patch ("Show in patch", ShowValueInPlace): the reader cannot see it.

Considered: only nodes found in the catalog; only real IOBoxes (isIOBox="true"); never slot pads (SlotId) or other
pads. default-iobox, forbidden-iobox and iobox-offset look at IOBoxes linked to exactly one pin. iobox-offset looks at
the pins of every node (the visibility of pins of other libraries as the file has it) and skips links with control
points.

Baseline (help/.padlint.json): intended exceptions, one entry per finding: patch (relative to the baseline's folder),
element Id, rule, optional reason. Findings in the baseline are not reported. vvvv keeps element Ids when it saves, so
entries survive manual editing. --accept replaces the entries of the given patches with their current findings and
keeps the reasons of entries that are still found.
"""
import glob, json, os, re, sys
import xml.etree.ElementTree as ET

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vl_node_api as api  # noqa: E402

P = '{property}'
DEFAULT_PATCHES = ('help/Qt/*.vl', 'help/*.vl', 'VL.Qt.Stride/help/*.vl', 'src/VL.Qt.Stride/help/manual-checks/*.vl', 'VL.Qt.Audio/help/*.vl')
DEFAULT_BASELINE = os.path.join(ROOT, 'help', '.padlint.json')
ERRORS = ('hidden-non-default', 'forbidden-iobox', 'missing-pin', 'shared-channel-iobox', 'comment-iobox',
          'stale-baseline')
HIDDEN_RULES = ('hidden-non-default', 'hidden-required')  # what --fix repairs
# An IOBox on these pins is an error: an IOBox on Interaction makes the element opaque to input.
FORBIDDEN_IOBOX = {'Interaction'}
# Pins whose value the node itself writes into the document (node name, pin name): Save Bounds of the Renderer stores
# the window geometry in the hidden Bounds pin (#143), so a value there is expected.
WRITTEN_BY_NODE = {('Renderer', 'Bounds')}
KNOWN_EXTRA_PINS = {'Node Context'}  # written by vvvv for every process node, hidden, not part of the catalog
CHANNEL_TYPE = 'VL.Lib.Reactive.IChannel<'
BOOL_CHANNEL_TYPE = 'VL.Lib.Reactive.IChannel<bool>'
# A node stored this much wider than it needs was stretched by hand (or by an agent).
STRETCH_TOLERANCE = 30
# Editor geometry (vvvv-fileformat skill, measured in vvvv): a pin is 5 wide, pins are at least 15 apart; the first pin
# sits 2 right of the node's left edge, the others spread over the width.
PIN_STEP = 20
IOBOX_TOLERANCE = 8
# The name of a node widens it: about 10 + 5.6 per character (node widths vvvv saved in 815193db: ComboBox 66, TabButton 63).
NAME_PAD, NAME_PX_PER_CHAR = 10, 5.6
# A title in font size 25 needs about 36 px per em of text (calibrated on the titles fixed in 815193db: cut off at
# 34.6 and below, fine at 37.7 and above); other font sizes scale with it.
TITLE_FONT_SIZE = 20
TITLE_PX_PER_EM_AT_25 = 36


class Finding:
    def __init__(self, rule, node, pin, element_id, reason):
        self.rule, self.node, self.pin, self.id, self.reason = rule, node, pin, element_id, reason

    @property
    def level(self):
        return 'error' if self.rule in ERRORS else 'hint'


# ---- XML reading ---------------------------------------------------------------------------------------------------

def node_name(node, catalog):
    """Catalog name of a vvvv node, or None if it is not a VL.Qt process node."""
    ref = node.find(P + 'NodeReference')
    if ref is None:
        return None
    names = [c.get('Name') for c in ref.findall('Choice') if c.get('Kind') == 'ProcessAppFlag']
    if not names or names[-1] not in catalog:
        return None
    # VL.Qt nodes sit under Qt, except those of VL.Qt.Stride in Stride's categories (QtTexture in Stride.Textures.Source).
    category = ref.get('LastCategoryFullName') or ''
    return names[-1] if category.startswith('Qt') or category == catalog[names[-1]]['category'] else None


def bounds(element):
    """Bounds="x,y[,w,h]" -> list of ints, or None."""
    text = element.get('Bounds')
    return [int(float(v)) for v in text.split(',')] if text else None


def comment_font_size(pad):
    """Font size of a comment pad (an IOBox with StringType Comment), None for other pads."""
    settings = pad.find(P + 'ValueBoxSettings')
    if settings is None or (settings.findtext(P + 'stringtype') or '') != 'Comment':
        return None
    return int(settings.findtext(P + 'fontsize') or 9)


def text_em(text):
    """Rough width of a text in em of a proportional sans-serif font (Segoe UI): enough to tell a cut-off title."""
    width = 0.0
    for ch in text:
        if ch in "iljtfrI.,:;!|'()":
            width += 0.3
        elif ch == ' ':
            width += 0.27
        elif ch in 'mwMW':
            width += 0.85
        elif ch.isupper() or ch.isdigit():
            width += 0.65 if ch.isupper() else 0.55
        else:
            width += 0.53
    return width


def min_width(count):
    """Width the pins of one row need (vvvv's pin bar: 5 per pin, 15 between)."""
    return PIN_STEP * (count - 1) + 5 if count > 0 else 0


def pin_x(node_x, width, index, count):
    """x of a pin: the first 2 right of the node's edge, the others spread over the width."""
    return node_x + 2 + (index * (width - 5) / (count - 1) if count > 1 else 0)


class NodeInfo:
    """A node of the patch: its catalog name (None for nodes of other libraries), its catalog form and its pins."""

    def __init__(self, element, name, spec_node):
        self.element, self.name, self.spec_node = element, name, spec_node
        self.bounds = bounds(element)
        self.pins = element.findall('Pin')

    def spec(self, pin):
        return api.find_pin(self.spec_node, pin.get('Name')) if self.spec_node else None

    def visible(self, pin):
        """True if vvvv shows the pin: IsHidden only hides an optional pin (or one vvvv knows nothing about here)."""
        if pin.get('IsHidden') != 'true':
            return True
        spec = self.spec(pin)
        return spec is not None and not spec['optional'] and not spec['group']

    def row(self, direction):
        """Visible pins of one direction ('InputPin' or 'OutputPin', which includes StateOutputPin) in file order."""
        return [p for p in self.pins if (p.get('Kind') or '').endswith(direction) and self.visible(p)
                and p.get('Name') not in KNOWN_EXTRA_PINS]

    def natural_width(self):
        """The width vvvv gives the node by itself: what the visible pins and the name need."""
        name = self.name or node_label(self.element)
        return max(min_width(len(self.row('InputPin'))), min_width(len(self.row('OutputPin'))),
                   NAME_PAD + NAME_PX_PER_CHAR * len(name))

    def stored_width(self):
        return self.bounds[2] if self.bounds and len(self.bounds) > 2 else 0

    def width(self):
        """The width vvvv draws: the stored one, at least the natural one."""
        return max(self.stored_width(), self.natural_width())


def check_patch(raw, catalog):
    """Findings of one patch (bytes of the .vl file) -> (list of Finding, set of element Ids in the patch)."""
    root = ET.fromstring(raw.decode('utf-8-sig'))
    ids = {e.get('Id') for e in root.iter() if e.get('Id')}
    nodes = []
    pins = {}  # pin Id -> (node name, pin element, catalog node of the matching overload); VL.Qt nodes only
    pin_owner = {}  # pin Id -> NodeInfo; every node
    for n in root.iter('Node'):
        name = node_name(n, catalog)
        spec_node = api.resolve_overload(catalog[name], [p.get('Name') for p in n.findall('Pin')]) if name else None
        info = NodeInfo(n, name, spec_node)
        nodes.append(info)
        for pin in info.pins:
            pin_owner[pin.get('Id')] = info
            if name:
                pins[pin.get('Id')] = (name, pin, spec_node)
    iopads = {p.get('Id'): p for p in root.iter('Pad') if p.get('isIOBox') == 'true' and p.get('SlotId') is None}
    peers, sources = {}, {}  # Id -> linked Ids; pin Id -> Ids linked into it
    bent = set()  # Ids at the ends of a link with control points
    for link in root.iter('Link'):
        lids = link.get('Ids', '').split(',')
        if len(lids) < 2:
            continue
        a, b = lids[0], lids[-1]  # source, sink; the ones in between are control points of the link
        peers.setdefault(a, []).append(b)
        peers.setdefault(b, []).append(a)
        sources.setdefault(b, []).append(a)
        if len(lids) > 2:
            bent.update((a, b))

    findings = []
    for pid, (name, pin, spec_node) in pins.items():
        pin_name = pin.get('Name')
        spec = api.find_pin(spec_node, pin_name)
        linked = peers.get(pid, [])
        if spec is None:
            if pin_name in KNOWN_EXTRA_PINS:
                continue
            if linked:
                findings.append(Finding('missing-pin', name, pin_name, pid,
                                        f'linked, but {name} has no pin "{pin_name}" (renamed or removed in C#)'))
            else:
                findings.append(Finding('unknown-pin', name, pin_name, pid,
                                        f'{name} has no pin "{pin_name}" (copied from an old patch?); vvvv drops it'))
            continue
        if pin.get('IsHidden') != 'true':
            continue
        if not spec['optional'] and not spec['group']:
            findings.append(Finding('hidden-required', name, pin_name, pid,
                                    'hidden, but not optional: vvvv shows it and the node gets wider'))
        elif spec['direction'] != 'in':
            continue
        elif sources.get(pid):
            findings.append(Finding('hidden-non-default', name, pin_name, pid, 'hidden, but linked'))
        elif (pin.get('DefaultValue') is not None and (name, pin_name) not in WRITTEN_BY_NODE
              and api.is_default(pin.get('DefaultValue'), spec) is False):
            findings.append(Finding('hidden-non-default', name, pin_name, pid,
                                    f'hidden, but holds "{pin.get("DefaultValue")}" (default "{spec["default"]}")'))

    for pad_id, pad in iopads.items():
        linked = peers.get(pad_id, [])
        if linked and comment_font_size(pad) is not None:
            owner = pin_owner.get(linked[0])
            findings.append(Finding('comment-iobox', owner.name or node_label(owner.element) if owner else '-', '-', pad_id,
                                    'a comment IOBox is linked to a pin; an IOBox showing a value is a plain IOBox '
                                    '(a String IOBox for text)'))
        channel_pins = [pins[x] for x in linked if x in pins and pad_id in sources.get(x, [])
                        and (api.find_pin(pins[x][2], pins[x][1].get('Name')) or {}).get('type', '').startswith(CHANNEL_TYPE)]
        if len(channel_pins) > 1:
            names = ', '.join(f'{n}.{p.get("Name")}' for n, p, _ in channel_pins)
            findings.append(Finding('shared-channel-iobox', channel_pins[0][0], channel_pins[0][1].get('Name'), pad_id,
                                    f'one IOBox feeds the channel pins {names}: each makes its own channel, so they '
                                    'do not share the state; link a Channel node instead'))
        elif channel_pins and api.find_pin(channel_pins[0][2], channel_pins[0][1].get('Name'))['type'] == BOOL_CHANNEL_TYPE:
            findings.append(Finding('bool-channel-iobox', channel_pins[0][0], channel_pins[0][1].get('Name'), pad_id,
                                    'a Boolean IOBox on a channel pin; link a Channel node (its Value pin takes the '
                                    'IOBox) so the state can be read and set from the patch'))
        if len(linked) != 1 or linked[0] not in pins:
            continue
        pid = linked[0]
        if pad_id not in sources.get(pid, []):
            continue  # an output IOBox: the pin feeds the pad
        name, pin, spec_node = pins[pid]
        spec = api.find_pin(spec_node, pin.get('Name'))
        if spec is None or spec['direction'] != 'in':
            continue
        if spec['name'] in FORBIDDEN_IOBOX:
            findings.append(Finding('forbidden-iobox', name, spec['name'], pad_id,
                                    'an IOBox here makes the element opaque to input; link an interaction node or nothing'))
        elif api.is_default(pad.get('Value'), spec):
            value = pad.get('Value', spec['default'])
            findings.append(Finding('default-iobox', name, pin.get('Name'), pad_id,
                                    f'IOBox holds the default "{value}"'))

    findings += check_geometry(nodes, iopads, peers, pin_owner, bent)
    findings += check_comments(root, nodes, sources)
    return findings, ids


def check_geometry(nodes, iopads, peers, pin_owner, bent):
    """stretched-node and iobox-offset."""
    findings = []
    for info in nodes:
        # Collecting nodes (a pin group: Row, Column, Group) are stretched on purpose to reach their inputs.
        if info.name is None or any(p['group'] for p in info.spec_node['pins']):
            continue
        natural = info.natural_width()
        if info.stored_width() > natural + STRETCH_TOLERANCE:
            findings.append(Finding('stretched-node', info.name, '-', info.element.get('Id'),
                                    f'width {info.stored_width()}, by itself about {natural:.0f}: write no width of '
                                    'your own, vvvv sizes the node'))
    for pad_id, pad in iopads.items():
        linked = peers.get(pad_id, [])
        if len(linked) != 1 or pad_id in bent or linked[0] not in pin_owner or comment_font_size(pad) is not None:
            continue
        pin_id = linked[0]
        info = pin_owner[pin_id]
        pin = next(p for p in info.pins if p.get('Id') == pin_id)
        row = info.row('OutputPin' if (pin.get('Kind') or '').endswith('OutputPin') else 'InputPin')
        pad_bounds = bounds(pad)
        if pin not in row or info.bounds is None or pad_bounds is None:
            continue
        x = pin_x(info.bounds[0], info.width(), row.index(pin), len(row))
        if abs(pad_bounds[0] - x) > IOBOX_TOLERANCE:
            findings.append(Finding('iobox-offset', info.name or node_label(info.element), pin.get('Name'), pad_id,
                                    f'IOBox at x {pad_bounds[0]}, its pin at x {x:.0f}'))
    return findings


def node_label(node):
    ref = node.find(P + 'NodeReference')
    names = [c.get('Name') for c in ref.findall('Choice')] if ref is not None else []
    return names[-1] if names else 'node'


def shows_value_in_place(pin):
    """True if the editor shows the pin's value at the node ("Show in patch")."""
    return any(child.tag == '{property}ShowValueInPlace' and (child.text or '').strip().lower() == 'true' for child in pin)


def check_comments(root, nodes, sources):
    """title-width and unshown-value."""
    findings = []
    features = None
    for pad in root.iter('Pad'):
        size = comment_font_size(pad)
        text = (pad.get('Value') or '').replace('\r\n', '\n')
        b = bounds(pad)
        if size is None or b is None or len(b) < 3:
            continue
        if size >= TITLE_FONT_SIZE and '\n' not in text:
            need = text_em(text) * TITLE_PX_PER_EM_AT_25 * size / 25
            if b[2] < need:
                findings.append(Finding('title-width', '-', '-', pad.get('Id'),
                                        f'title "{text}" needs a width of about {need:.0f}, the box has {b[2]}'))
        first = text.split('\n', 1)[0]
        if size < TITLE_FONT_SIZE and '[Qt' in first and features is None:
            features = text
    if features is None:
        return findings
    headline = features.split('\n', 1)[0]
    for info in nodes:
        if info.name is None or not re.search(r'(?<![\w(])' + re.escape(info.name) + r'(?![\w)])', headline):
            continue
        for pin in info.pins:
            spec = info.spec(pin)
            value = pin.get('DefaultValue')
            if (spec is None or spec['direction'] != 'in' or value is None or not info.visible(pin)
                    or sources.get(pin.get('Id')) or shows_value_in_place(pin) or api.is_default(value, spec) is not False):
                continue
            if re.search(r'(?<!\w)' + re.escape(spec['name']) + r'(?!\w)', features):
                findings.append(Finding('unshown-value', info.name, spec['name'], pin.get('Id'),
                                        f'the features name {spec["name"]}, but its value "{value}" sits in the pin; '
                                        'show it with an IOBox'))
    return findings


def fix_hidden(raw, pin_ids):
    """Makes the given pins visible: removes their IsHidden="true", nothing else."""
    for pid in pin_ids:
        raw, n = re.subn(rb'(<Pin\s[^>]*?Id="' + re.escape(pid.encode()) + rb'"[^>]*?)\s+IsHidden="true"', rb'\1', raw)
        if n != 1:
            raise RuntimeError(f'pin {pid}: IsHidden not found exactly once')
    return raw


# ---- baseline ------------------------------------------------------------------------------------------------------

def load_baseline(path):
    if not os.path.exists(path):
        return []
    with open(path, encoding='utf-8') as f:
        return json.load(f).get('entries', [])


def save_baseline(path, entries):
    entries = sorted(entries, key=lambda e: (e['patch'], e['rule'], e['id']))
    data = {
        'about': 'Intended exceptions for tools/vl-patch-check.py: patch (relative to this folder), element Id, rule, '
                 'reason. Update with: python tools/vl-patch-check.py --accept <patch.vl>',
        'entries': [{k: e[k] for k in ('patch', 'id', 'rule', 'reason') if k in e} for e in entries],
    }
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(data, f, indent=2, ensure_ascii=False)
        f.write('\n')


def rel_or_abs(path, start):
    """Path relative to start; the absolute path if there is none (other drive on Windows)."""
    try:
        return os.path.relpath(os.path.abspath(path), start)
    except ValueError:
        return os.path.abspath(path)


def patch_key(path, baseline_path):
    return rel_or_abs(path, os.path.dirname(os.path.abspath(baseline_path))).replace(os.sep, '/')


def display(path):
    rel = rel_or_abs(path, ROOT)
    return (path if rel.startswith('..') else rel).replace(os.sep, '/')


# ---- main ----------------------------------------------------------------------------------------------------------

def expand(args):
    files = []
    for a in args or [os.path.join(ROOT, p) for p in DEFAULT_PATCHES]:
        matches = sorted(glob.glob(a)) if any(c in a for c in '*?[') else [a]
        files += [m for m in matches if m not in files]
    return files


def main(argv):
    opts = {a.split('=', 1)[0]: (a.split('=', 1)[1] if '=' in a else True) for a in argv if a.startswith('--')}
    unknown = set(opts) - {'--fix', '--accept', '--reason', '--baseline', '--quiet', '--strict'}
    if unknown:
        print(f'unknown option(s): {", ".join(sorted(unknown))}', file=sys.stderr)
        return 2
    files = expand([a for a in argv if not a.startswith('--')])
    if opts.get('--accept') and not [a for a in argv if not a.startswith('--')]:
        print('--accept needs the patch files to accept', file=sys.stderr)
        return 2
    baseline_path = opts.get('--baseline', DEFAULT_BASELINE)
    baseline = load_baseline(baseline_path)
    catalog = api.load_catalog()

    errors = hints = fixed = 0
    keys = set()
    for f in files:
        if not os.path.isfile(f):
            print(f'{display(f)}: not found', file=sys.stderr)
            errors += 1
            continue
        raw = open(f, 'rb').read()
        findings, ids = check_patch(raw, catalog)
        key = patch_key(f, baseline_path)
        keys.add(key)
        if opts.get('--accept'):
            old = {(e['id'], e['rule']): e for e in baseline if e['patch'] == key}
            baseline = [e for e in baseline if e['patch'] != key]
            for x in findings:
                reason = old.get((x.id, x.rule), {}).get('reason') or (opts['--reason'] if isinstance(opts.get('--reason'), str) else '')
                baseline.append(dict(patch=key, id=x.id, rule=x.rule, reason=reason))
            print(f'{display(f)}: {len(findings)} finding(s) in the baseline')
            continue
        accepted = {(e['id'], e['rule']) for e in baseline if e['patch'] == key}
        open_findings = [x for x in findings if (x.id, x.rule) not in accepted]
        found = {(x.id, x.rule) for x in findings}
        for e in baseline:
            if e['patch'] != key or (e['id'], e['rule']) in found:
                continue
            why = 'element no longer exists' if e['id'] not in ids else 'no longer found'
            open_findings.append(Finding('stale-baseline', '-', '-', e['id'],
                                         f'baseline entry for {e["rule"]}: {why}; run --accept on this patch'))
        to_fix = [x for x in open_findings if x.rule in HIDDEN_RULES] if opts.get('--fix') else []
        if to_fix:
            open(f, 'wb').write(fix_hidden(raw, sorted({x.id for x in to_fix})))
        for x in open_findings:
            tag = 'fixed' if x in to_fix else x.level
            print(f'{display(f)}: {tag} {x.rule} {x.node}.{x.pin} [{x.id}]: {x.reason}')
            if x in to_fix:
                fixed += 1
            elif x.level == 'error':
                errors += 1
            else:
                hints += 1
    if opts.get('--accept'):
        save_baseline(baseline_path, baseline)
        return 0
    # entries of patches that no longer exist
    for e in baseline:
        if e['patch'] not in keys and not os.path.exists(os.path.join(os.path.dirname(os.path.abspath(baseline_path)), e['patch'])):
            print(f'{e["patch"]}: error stale-baseline -.- [{e["id"]}]: baseline entry for {e["rule"]}: patch no longer exists')
            errors += 1
    if not opts.get('--quiet'):
        print(f'{len(files)} patch(es): {errors} error(s), {hints} hint(s)' + (f', {fixed} fixed' if fixed else '')
              + (' (--strict: hints fail)' if opts.get('--strict') and hints else ''))
    return 1 if errors or (opts.get('--strict') and hints) else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
