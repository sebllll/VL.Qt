using System;
using System.Collections.Immutable;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.IO;
using VL.Lib.IO.Notifications;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt;
using VL.Qt.Elements;
using VL.Qt.Interop;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Wire;
using QtRect = VL.Qt.Elements.Rectangle;

// Mouse input to elements in a Group that lie left of / above its origin: an element is hit where it is drawn, whatever
// contains the Group. Qt caches per item whether all its children lie inside it, at the first event and for good, and skips the
// item for positions outside its (0, 0, w, h) then; so every case runs in a scene of its own per handler: only a Click (press), only
// a Hover or only a Drag at the target. Window 800 x 600 DIP: Normalized has its origin at (400, 300) and 300 DIP per
// unit, DIPTopLeft has 100 DIP per unit. The cases with a letter are those of the first bug report.
[TestFixture, NonParallelizable]
public static class GroupInputTest
{
    private const int Width = 800, Height = 600;
    private static readonly Color4 s_background = new(0.125f, 0.125f, 0.125f, 1);

    /// <summary>Input to elements left of / above the origin of a Group.</summary>
    [Test, Category("group-input")]
    public static void GroupInput() => Scenario.Run(Run);

    private enum Handler { Press, Hover, Drag }

    /// <summary>A scene with one target (one handler), in a window or offscreen (the input path of QtTexture).</summary>
    private sealed class Rig : IDisposable
    {
        private readonly Scenario _s;
        private readonly string _tag;
        private readonly Space _space;
        private readonly Handler _handler;
        private readonly WindowScene? _window;
        private readonly OffscreenScene? _offscreen;
        private readonly HoverNode _hoverNode = new(new NodeLog().Errors);
        private readonly ClickNode _clickNode = new(new NodeLog().Errors);
        private readonly DragNode _dragNode = new(new NodeLog().Errors);
        private readonly IChannel<bool> _state = Channel.Create(false);
        private Func<Interaction, Element> _build;
        private Interaction? _interaction;
        private Element? _tree;

        public Rig(Scenario s, string tag, Space space, Handler handler, bool offscreen, Func<Interaction, Element> build)
        {
            _s = s;
            _tag = $"{tag}, {handler.ToString().ToLowerInvariant()}";
            _space = space;
            _handler = handler;
            _build = build;
            if (offscreen)
                _offscreen = new OffscreenScene(new OccurrenceRegistry(), new InteractionRegistry(), Width, Height);
            else
                _window = new WindowScene(new OccurrenceRegistry(), new InteractionRegistry(), "VL.Qt group input test", new RectangleF(100, 100, Width, Height));
            s.Check((_window?.Window ?? _offscreen!.Handle) != SceneHandle.Null, $"{_tag}: scene created");
            Frames();
        }

        public ItemMirror Root => (_window?.Reconciler ?? _offscreen!.Reconciler).Root!;

        /// <summary>Replaces the tree: the elements at the same place keep their items.</summary>
        public void Show(Func<Interaction, Element> build)
        {
            _build = build;
            _tree = null;
            Frames();
        }

        /// <summary>Moves an element with its item (the reconciler would create a new one below another parent).</summary>
        public void Reparent(ItemMirror item, ItemMirror parent)
        {
            Frame(() => _window!.Commands.Reparent(item.Id, parent.Id, 0));
            Frames();
        }

        /// <summary>Checks that the target gets the press, the hover or the drag from a position in DIP, or that it does not.</summary>
        public void Expect(bool hit, float x, float y, string what)
        {
            Send(TestProtocol.Mouse.Move, x, y);
            if (_handler != Handler.Hover)
                Send(TestProtocol.Mouse.Press, x, y);
            float end = 0;
            if (_handler == Handler.Drag)
            {
                // Past the drag threshold; the target stays where it is.
                for (int i = 0; i < 4; i++)
                    Send(TestProtocol.Mouse.Move, x + (end += 10), y + end);
            }
            Frames();
            _s.Check(_state.Value == hit, $"{_tag}: {what} ({x}, {y}) {(hit ? "hits" : "does not hit")} ({_state.Value})");
            if (_handler == Handler.Hover)
                return;
            Send(TestProtocol.Mouse.Release, x + end, y + end);
            Frames();
            if (hit)
                _s.Check(!_state.Value, $"{_tag}: {what} ({x}, {y}) released ({_state.Value})");
        }

        private void Send(int type, float x, float y)
        {
            if (_window is not null)
            {
                NativeTest.vlqt_test_send_mouse(_window.Window, type, x, y);
                return;
            }
            var position = new Vector2(x, y);
            var area = new Vector2(Width, Height);
            _offscreen!.Input.Notify(type switch
            {
                TestProtocol.Mouse.Press => new MouseDownNotification(position, area, MouseButtons.Left, Keys.None, this),
                TestProtocol.Mouse.Release => new MouseUpNotification(position, area, MouseButtons.Left, Keys.None, this),
                _ => new MouseMoveNotification(position, area, Keys.None, this),
            });
        }

        // An event of one frame is pulled by the node in the next one.
        private void Frames()
        {
            for (int i = 0; i < 3; i++)
                Frame(null);
        }

        private void Frame(Action? commands)
        {
            var interaction = _handler switch
            {
                Handler.Hover => _hoverNode.Update(null, _state),
                Handler.Drag => _dragNode.Update(null, _state, null, false, DragAxis.Both, default, default, PointerButtons.Left, PointerDevices.All),
                _ => _clickNode.Update(null, _state, null, null, null, PointerButtons.Left, PointerDevices.All),
            };
            if (_tree is null || !ReferenceEquals(interaction, _interaction))
            {
                _interaction = interaction;
                _tree = _build(interaction);
            }
            if (_window is not null)
            {
                _window.Update(_tree, _space, s_background, true, true, "VL.Qt group input test");
                commands?.Invoke();
                _window.ApplyCommands();
                _s.Pump(1);
                _window.AfterEvents();
            }
            else
            {
                _offscreen!.Update(_tree, _space, s_background, true, true);
                _offscreen.ApplyCommands();
                _s.Pump(1);
                _offscreen.PollEvents();
            }
            var error = _window?.Error ?? _offscreen!.Error;
            if (error.Length > 0)
                _s.Check(false, $"{_tag}: {error}");
        }

        public void Dispose()
        {
            _window?.Dispose();
            _offscreen?.Dispose();
            _hoverNode.Dispose();
            _clickNode.Dispose();
            _dragNode.Dispose();
            _s.Pump(1);
        }
    }

    private static Matrix At(float x, float y) => Matrix.Translation(x, y, 0);

    /// <summary>A square around (x, y); the target when it has an interaction.</summary>
    private static QtRect Square(float x, float y, float size, Interaction? interaction = null) => new()
    {
        Size = new Vector2(size, size),
        Anchor = RectangleAnchor.Center,
        Transform = At(x, y),
        Fill = new Color4(1, 0.6f, 0, 1),
        Interaction = interaction,
    };

    private static Group Group(float x, float y, params ImmutableArray<Element> children) => new() { Transform = At(x, y), Children = children };

    private static void Run(Scenario s)
    {
        void Case(string tag, Space space, Func<Interaction, Element> build, Action<Rig> check, bool offscreen = false)
        {
            foreach (var handler in Enum.GetValues<Handler>())
            {
                using var rig = new Rig(s, tag, space, handler, offscreen, build);
                check(rig);
            }
        }

        // The cases of the bug report.
        Case("A: no Group", Space.Normalized, i => Square(-0.5f, -0.4f, 0.6f, i),
            r => r.Expect(true, 250, 180, "the target"));
        Case("B: left of the origin", Space.Normalized, i => Group(0, 0, Square(-0.5f, 0.4f, 0.6f, i)),
            r => r.Expect(true, 250, 420, "the target"));
        Case("C: above the origin", Space.Normalized, i => Group(0, 0, Square(0.5f, -0.4f, 0.6f, i)),
            r => r.Expect(true, 550, 180, "the target"));
        Case("D, E: around the origin", Space.Normalized, i => Group(0, 0, Square(0, 0, 1, i)), r =>
        {
            r.Expect(true, 500, 400, "the positive quadrant");
            r.Expect(true, 300, 200, "the negative quadrant");
            r.Expect(false, 200, 200, "beside the target");
        });
        Case("F: moved Group", Space.DIPTopLeft, i => Group(3, 3, Square(-0.5f, -0.4f, 0.6f, i)),
            r => r.Expect(true, 250, 260, "the target"));
        Case("H: Group at negative coordinates", Space.Normalized, i => Group(-2, -2, Square(1.5f, 1.6f, 0.6f, i)),
            r => r.Expect(true, 250, 180, "the target"));

        // As F with bounds that are exact in float.
        Case("moved Group, exact bounds", Space.DIPTopLeft, i => Group(3, 3, Square(-0.5f, -0.5f, 0.5f, i)),
            r => r.Expect(true, 250, 250, "the target"));
        Case("Auto Size off", Space.Normalized, i => new Group { AutoSize = false, Children = [Square(-0.5f, -0.4f, 0.6f, i)] },
            r => r.Expect(true, 250, 180, "the target"));
        Case("Auto Size off, a size", Space.DIPTopLeft,
            i => Group(4, 3, new Group { AutoSize = false, Size = new Vector2(2, 2), Anchor = RectangleAnchor.Center, Children = [Square(-0.5f, -0.5f, 0.5f, i)] }),
            r => r.Expect(true, 350, 250, "the target"));

        // Containers around the Group.
        Case("Group in a Group", Space.Normalized, i => Group(0.1f, 0.1f, Group(0.1f, 0.1f, Square(-0.5f, -0.5f, 0.5f, i))),
            r => r.Expect(true, 310, 210, "the target"));
        Case("Group with a sibling inside", Space.DIPTopLeft,
            i => Group(3, 3, Group(0.5f, 0.5f, Square(-1, -1, 0.5f, i)), Group(0, 0, Square(1, 1, 0.5f))),
            r => r.Expect(true, 250, 250, "the target"));
        Case("Group in a Row", Space.DIPTopLeft, i => Row(3, Group(0, 0, Square(-0.5f, -0.5f, 0.5f, i)), Group(0, 0, Square(1, 1, 0.5f))),
            r => r.Expect(true, 250, 250, "the target"));
        Case("Group in a Frame", Space.DIPTopLeft, i => Frame(Group(0, 0, Square(-0.5f, -0.5f, 0.5f, i))),
            r => r.Expect(true, 250, 250, "the target"));

        // What Qt cached at the first event does not outlive a change of the tree.
        Case("moved over the origin", Space.Normalized, i => Group(0, 0, Square(0.5f, 0.4f, 0.6f, i)), r =>
        {
            r.Expect(true, 550, 420, "the target at first");
            r.Show(i => Group(0, 0, Square(-0.5f, -0.4f, 0.6f, i)));
            r.Expect(true, 250, 180, "the moved target");
            r.Expect(false, 550, 420, "its former place");
        });
        Case("moved over the origin in a Row", Space.DIPTopLeft, i => Row(3, Group(0, 0, Square(0.5f, 0.5f, 0.5f, i))), r =>
        {
            r.Expect(true, 350, 350, "the target at first");
            r.Show(i => Row(3, Group(0, 0, Square(-0.5f, -0.5f, 0.5f, i))));
            r.Expect(true, 250, 250, "the moved target");
        });
        Case("Row moved to another Group", Space.DIPTopLeft,
            i => Group(0, 0, Group(3, 3, Row(0, Group(0, 0, Square(-0.5f, -0.5f, 0.5f, i)))), Group(5, 3, Square(0.5f, 0.5f, 0.5f))), r =>
        {
            r.Expect(true, 250, 250, "the target at first");
            r.Expect(false, 450, 250, "the new place before the move");
            var groups = r.Root.Children;
            r.Reparent(groups[0].Children[0], groups[1]);
            r.Expect(true, 450, 250, "the moved target");
        });

        // Clip cuts the input like the drawing, also next to a Group whose content lies outside. Only for a Group whose bounds start
        // at its origin: for any other one with Clip on Qt tests (0, 0, w, h) instead of the bounds.
        Case("Clip", Space.DIPTopLeft, i => Group(3, 3, Clipped(i), Group(0, 0, Square(-1.5f, -1.5f, 0.5f))), r =>
        {
            r.Expect(true, 350, 350, "inside the clip");
            r.Expect(false, 450, 450, "right of and below the clip");
            r.Expect(false, 250, 250, "left of and above the clip");
        });

        if (!OperatingSystem.IsWindows() || s.QuickSoftware)
            s.Skip("group-input offscreen: offscreen scenes need Direct3D 11");
        else
            Case("offscreen: left of and above the origin", Space.Normalized, i => Group(0, 0, Square(-0.5f, -0.4f, 0.6f, i)), r =>
            {
                r.Expect(true, 250, 180, "the target");
                r.Expect(false, 550, 420, "beside the target");
            }, offscreen: true);

        // A 1 x 1 Group with a target of 4 x 4 around its origin.
        static Group Clipped(Interaction i) => new() { AutoSize = false, Size = new Vector2(1, 1), Clip = true, Children = [Square(0, 0, 4, i)] };
        static Row Row(float at, params ImmutableArray<Element> children) => new() { Transform = At(at, at), Children = children };
        static Frame Frame(params ImmutableArray<Element> children) => new() { Transform = At(3, 3), Padding = 0f, Children = children };
    }
}
