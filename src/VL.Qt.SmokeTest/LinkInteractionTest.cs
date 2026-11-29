using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Reactive;
using Stride.Core.Mathematics;
using VL.Lib.Reactive;
using VL.Qt;
using VL.Qt.Elements;
using VL.Qt.Interop;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Wire;

// The Link node at a Text, node level (node -> Text element -> reconciler -> QtNative -> FeedbackRouter -> pull -> channels):
// the link under the mouse and the clicks, for Html and for a Rich Text chain (Span with a link). The text sits at the top left of
// the window in a large font, so the first word is a link at a known place; the rest of the element, and the window beyond it, is
// not. A click is a press and a release on the same link. A plain Text gets no handler and the node says so once.
// Mouse input comes from the TEST export vlqt_test_send_mouse (real pointer input is ignored by the test windows).
[TestFixture, NonParallelizable]
public static class LinkInteractionTest
{
    /// <summary>Hover and click a link in Html and in a Rich Text chain; a plain Text has no links.</summary>
    [Test, Category("link-node")]
    public static void LinkNode() => Scenario.Run(Run);

    private const string Address = "https://example.org/a?x=1&ä";

    // The text element covers (0, 0, 600, 400) DIP; the first word, at 30 px, is a link at about (0..130, 0..40).
    private const float OnLinkX = 20, OnLinkY = 15;
    private const float OffLinkX = 500, OffLinkY = 300;
    private const float OutsideX = 700, OutsideY = 500;

    private sealed class Rig : IDisposable
    {
        private readonly Scenario _s;
        private readonly string _tag;
        private readonly CommandWriter _cmd = new();
        private readonly Reconciler _rec;
        private readonly byte[] _buf = new byte[1 << 16];
        private readonly TextNode _text = new(new NodeLog().Errors);
        private readonly LinkNode _link;
        private readonly ClickNode _click = new(new NodeLog().Errors);
        public bool WithClick;
        // With Click: true chains Click → Link, false Link → Click.
        public bool ClickFirst;
        public readonly IChannel<Unit> ClickChannel = Channel.Create(Unit.Default);
        public int ClickCount;
        private readonly SceneHandle W;
        public readonly IChannel<string> Hovered = Channel.Create("start");
        public readonly IChannel<string> Clicked = Channel.Create("");
        public readonly List<string> Clicks = new();
        public Func<Interaction?, Element> Scene = _ => throw new InvalidOperationException();
        private readonly IDisposable _subscription;
        private readonly IDisposable _clickSubscription;

        public Rig(string tag, Scenario s)
        {
            _tag = tag;
            _s = s;
            _link = new LinkNode(new NodeLog().Errors);
            _rec = new Reconciler(_cmd, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
            W = NativeCalls.CreateWindow(800, 600, "VL.Qt " + tag + " test");
            s.Check(W != SceneHandle.Null, tag + ": window_create");
            Native.vlqt_window_show(W);
            _subscription = Clicked.Subscribe(Clicks.Add);
            _clickSubscription = ClickChannel.Subscribe(_ => ClickCount++);
            ClickCount = 0;
            Clicks.Clear();
        }

        public TextNode Text => _text;

        public void Frame()
        {
            Interaction? chain;
            if (WithClick && ClickFirst)
                chain = _link.Update(ClickUpdate(null), Hovered, Clicked);
            else if (WithClick)
                chain = ClickUpdate(_link.Update(null, Hovered, Clicked));
            else
                chain = _link.Update(null, Hovered, Clicked);
            _cmd.Clear();
            _rec.Update(Scene(chain), SpaceMapping.Default);
            if (_cmd.Length > 0)
            {
                var rc = Native.Apply(W, _cmd.EndFrame());
                _s.Check(rc == 0, $"{_tag}: apply ({rc}) {(rc != 0 ? Native.LastError() : "")}");
            }
            _s.Pump(1);
            int n = NativeCalls.Poll(W, _buf);
            _s.Check(n >= 0, $"{_tag}: poll ({n})");
            var res = _rec.FeedbackRouter.Dispatch(_buf.AsSpan(0, Math.Max(n, 0)));
            _s.Check(res.Error is null, $"{_tag}: dispatch ({res.Error})");
        }

        // Event in frame 1, pulled by the node in frame 2.
        public void Frames(int count = 3) { for (int i = 0; i < count; i++) Frame(); }
        public void Mouse(int type, float x, float y) => NativeTest.vlqt_test_send_mouse(W, type, x, y);
        public void Move(float x, float y) { Mouse(TestProtocol.Mouse.Move, x, y); Frames(); }

        public int Handlers() => NativeTest.vlqt_test_handler_count(W, _rec.Root?.Id ?? 0);

        private Interaction ClickUpdate(Interaction? input)
            => _click.Update(input, null, ClickChannel, null, null, PointerButtons.Left, PointerDevices.All);

        public void Dispose()
        {
            _subscription.Dispose();
            _clickSubscription.Dispose();
            _cmd.Clear();
            _rec.Update(null, SpaceMapping.Default);
            if (_cmd.Length > 0)
                _s.Check(Native.Apply(W, _cmd.EndFrame()) == 0, _tag + ": clear");
            _link.Dispose();
            _click.Dispose();
            _text.Dispose();
            Native.vlqt_scene_destroy(W);
            _s.Pump(1);
        }
    }

    private static Element HtmlScene(Rig rig, Interaction? chain)
        => rig.Text.UpdateText(size: new Vector2(6, 4), text: $"<a href=\"https://example.org/a?x=1&amp;ä\">Link</a> and some plain text", fontSize: 0.3f,
            wrap: TextWrap.WordWrap, format: TextFormat.Html, interaction: chain).Element;

    private static void Exercise(Scenario s, string tag, Func<Rig, Interaction?, Element> scene)
    {
        using var rig = new Rig(tag, s);
        rig.Scene = chain => scene(rig, chain);

        rig.Move(OutsideX, OutsideY);
        s.Check(rig.Handlers() == 2, $"{tag}: the link handler is a tap and a hover handler at the text ({rig.Handlers()})");
        s.Check(rig.Hovered.Value == "" && rig.Hovered.LatestAuthor == "Qt", $"{tag}: Hovered Link is empty to begin with, author Qt ('{rig.Hovered.Value}')");

        rig.Move(OnLinkX, OnLinkY);
        s.Check(rig.Hovered.Value == Address, $"{tag}: Hovered Link over the link ('{rig.Hovered.Value}')");

        rig.Move(OffLinkX, OffLinkY);
        s.Check(rig.Hovered.Value == "", $"{tag}: empty over the text but off the link ('{rig.Hovered.Value}')");

        rig.Move(OnLinkX, OnLinkY);
        s.Check(rig.Hovered.Value == Address, $"{tag}: hovered again");
        rig.Move(OutsideX, OutsideY);
        s.Check(rig.Hovered.Value == "", $"{tag}: empty after the mouse left the element ('{rig.Hovered.Value}')");

        // A click: press and release on the link.
        rig.Clicks.Clear();
        rig.Move(OnLinkX, OnLinkY);
        rig.Mouse(TestProtocol.Mouse.Press, OnLinkX, OnLinkY);
        rig.Frames();
        s.Check(rig.Clicks.Count == 0, $"{tag}: no click before the release");
        rig.Mouse(TestProtocol.Mouse.Release, OnLinkX, OnLinkY);
        rig.Frames();
        s.Check(rig.Clicks.Count == 1 && rig.Clicks[0] == Address && rig.Clicked.LatestAuthor == "Qt",
            $"{tag}: one click with the address ({rig.Clicks.Count}: {string.Join("|", rig.Clicks)})");
        rig.Frames();
        s.Check(rig.Clicks.Count == 1, $"{tag}: the click is an event, not repeated");

        // No click: the press is off the link; or the release is.
        rig.Clicks.Clear();
        rig.Move(OffLinkX, OffLinkY);
        rig.Mouse(TestProtocol.Mouse.Press, OffLinkX, OffLinkY);
        rig.Mouse(TestProtocol.Mouse.Release, OffLinkX, OffLinkY);
        rig.Frames();
        s.Check(rig.Clicks.Count == 0, $"{tag}: a click beside the link gives nothing ({rig.Clicks.Count})");

        rig.Move(OnLinkX, OnLinkY);
        rig.Mouse(TestProtocol.Mouse.Press, OnLinkX, OnLinkY);
        rig.Frames();
        rig.Mouse(TestProtocol.Mouse.Move, OffLinkX, OffLinkY);
        rig.Mouse(TestProtocol.Mouse.Release, OffLinkX, OffLinkY);
        rig.Frames();
        s.Check(rig.Clicks.Count == 0, $"{tag}: pressed on the link, released beside it gives nothing ({rig.Clicks.Count})");

        // Two clicks in a row: two events with the same address, also when equal.
        rig.Move(OnLinkX, OnLinkY);
        for (int i = 0; i < 2; i++)
        {
            rig.Mouse(TestProtocol.Mouse.Press, OnLinkX, OnLinkY);
            rig.Mouse(TestProtocol.Mouse.Release, OnLinkX, OnLinkY);
            rig.Frames();
        }
        s.Check(rig.Clicks.Count == 2 && rig.Clicks[0] == Address && rig.Clicks[1] == Address, $"{tag}: two clicks, two events ({rig.Clicks.Count})");
    }

    private static void Run(Scenario s)
    {
        Exercise(s, "link-html", HtmlScene);

        // The chain: the first span is a link (the text of a Span is not read as Html).
        Exercise(s, "link-chain", (rig, chain) => rig.Text.UpdateText(size: new Vector2(6, 4), fontSize: 0.3f, wrap: TextWrap.WordWrap,
            interaction: chain, richText: RichText.Empty.AddSpan("Link", null, TextRole.None, Address).AddSpan(" and some plain text", null, TextRole.None, "")).Element);

        // As in the help patch: a style sheet with a Link style, and a span whose style changes every frame (an animated axis), so
        // the chain is another one each frame.
        var frame = 0;
        var linkSheet = new TextStyleSheet { Link = new TextStyle { Color = new Color4(0.15f, 0.78f, 1, 1) } };
        Exercise(s, "link-chain-animated", (rig, chain) => rig.Text.UpdateText(size: new Vector2(6, 4), fontSize: 0.3f, wrap: TextWrap.WordWrap,
            interaction: chain, textStyleSheet: linkSheet, richText: RichText.Empty.AddSpan("Link", null, TextRole.None, Address)
                .AddSpan(" and ", null, TextRole.None, "")
                .AddSpan("motion", new TextStyle { VariableAxes = VL.Lib.Collections.Spread.Create(new FontAxis("wght", 300 + frame++ % 400)) }, TextRole.None, "")
                .AddParagraph(null, TextRole.None).AddSpan("Plain text, then a", null, TextRole.None, "").AddLineBreak()
                .AddSpan("link to vvvv.org", null, TextRole.None, "https://vvvv.org")).Element);

        // Link and Click in one chain at the same Text, in both orders: two tap handlers and a hover handler; each press reports
        // to Click, the link clicks only on the link (its tap handler only watches the press and leaves it to Click).
        foreach (var clickFirst in new[] { true, false })
        {
            var tag = clickFirst ? "click-link" : "link-click";
            using var rig = new Rig(tag, s);
            rig.WithClick = true;
            rig.ClickFirst = clickFirst;
            rig.Scene = chain => HtmlScene(rig, chain);
            rig.Move(OutsideX, OutsideY);
            s.Check(rig.Handlers() == 3, $"{tag}: link (tap, hover) and click handler ({rig.Handlers()})");

            rig.Move(OnLinkX, OnLinkY);
            rig.Mouse(TestProtocol.Mouse.Press, OnLinkX, OnLinkY);
            rig.Mouse(TestProtocol.Mouse.Release, OnLinkX, OnLinkY);
            rig.Frames();
            s.Check(rig.Clicks.Count == 1 && rig.Clicks[0] == Address && rig.ClickCount == 1,
                $"{tag}: a click on the link reaches Link and Click ({rig.Clicks.Count} link, {rig.ClickCount} click)");

            rig.Move(OffLinkX, OffLinkY);
            rig.Mouse(TestProtocol.Mouse.Press, OffLinkX, OffLinkY);
            rig.Mouse(TestProtocol.Mouse.Release, OffLinkX, OffLinkY);
            rig.Frames();
            s.Check(rig.Clicks.Count == 1 && rig.ClickCount == 2,
                $"{tag}: a click beside the link reaches only Click ({rig.Clicks.Count} link, {rig.ClickCount} click)");
            s.Check(rig.Hovered.Value == "", $"{tag}: hover still works beside the link");

            rig.Move(OnLinkX, OnLinkY);
            s.Check(rig.Hovered.Value == Address, $"{tag}: hover over the link");
            rig.Mouse(TestProtocol.Mouse.Press, OnLinkX, OnLinkY);
            rig.Frames();
            rig.Mouse(TestProtocol.Mouse.Move, OffLinkX, OffLinkY);
            rig.Mouse(TestProtocol.Mouse.Release, OffLinkX, OffLinkY);
            rig.Frames();
            s.Check(rig.Clicks.Count == 1 && rig.ClickCount == 3,
                $"{tag}: pressed on the link, released beside it reaches only Click ({rig.Clicks.Count} link, {rig.ClickCount} click)");
        }

        // A plain Text has no links: no handler, one warning at the node.
        {
            using var rig = new Rig("link-plain", s);
            rig.Scene = chain => rig.Text.UpdateText(size: new Vector2(6, 4), text: "Link and some plain text", fontSize: 0.3f, interaction: chain).Element;
            rig.Move(OnLinkX, OnLinkY);
            rig.Mouse(TestProtocol.Mouse.Press, OnLinkX, OnLinkY);
            rig.Mouse(TestProtocol.Mouse.Release, OnLinkX, OnLinkY);
            rig.Frames();
            s.Check(rig.Handlers() == 0, $"link-plain: no handler at a plain Text ({rig.Handlers()})");
            s.Check(rig.Hovered.Value == "" && rig.Clicks.Count == 0, $"link-plain: nothing reported ('{rig.Hovered.Value}', {rig.Clicks.Count})");
        }
    }
}