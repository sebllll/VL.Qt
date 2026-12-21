using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using Rectangle = VL.Qt.Elements.Rectangle;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>StackView node: description, VALUE (top page) after the pages, resend when the page count changes, clamp, no user events.</summary>
    public class StackViewNodeTests
    {
        private static readonly Vector2 DefaultSize = new(4, 3);
        private StackViewNode _node = null!;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new StackViewNode(new RecordingMessages().Errors);
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private static Spread<IElement?> Pages(int count) => Enumerable.Range(0, count).Select(_ => (IElement?)new Rectangle()).ToSpread();

        private StackView Update(out int value, Spread<IElement?> pages, IChannel<int>? channel = null, bool enabled = true, bool autoSize = false)
            => (StackView)_node.Update(pages, autoSize, DefaultSize, default, RectangleAnchor.TopLeft, channel, enabled,
                1, false, false, null, null, null, out value, out _, out _);

        private string[] Frame(out int value, Spread<IElement?> pages, IChannel<int>? channel = null, bool enabled = true, bool autoSize = false)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, pages, channel, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(Spread<IElement?> pages, IChannel<int>? channel = null) => Frame(out _, pages, channel);

        private static string SetValue(int v) => $"SET 1 Value i32({v})";

        private static string[] Values(string[] cmds) => cmds.Where(c => c.StartsWith("SET 1 Value ", StringComparison.Ordinal)).ToArray();

        [Test]
        public void Defaults_NoPages()
        {
            var s = Update(out int value, Spread<IElement?>.Empty);
            Assert.That(s.Type, Is.EqualTo(ElementType.StackView));
            Assert.That((ushort)ElementType.StackView, Is.EqualTo(Protocol.ElementType.StackView));
            Assert.That((ushort)ElementType.StackView, Is.EqualTo((ushort)47));
            Assert.That((s.Index, s.Enabled, s.AutoSize), Is.EqualTo((-1, true, false)));
            Assert.That(value, Is.EqualTo(-1));
            var d = new StackView();
            Assert.That((d.Index, d.Enabled, d.AutoSize), Is.EqualTo((0, true, true)), "like QtNative");
        }

        [Test]
        public void Reconciler_ChangeDetection_OnlyEnabledAndAutoSize()
        {
            var pages = Pages(2);
            var cmds = Frame(pages);
            Assert.That(cmds, Does.Contain("CREATE 1 StackView"));
            Assert.That(Frame(pages), Is.Empty);
            Assert.That(Frame(out _, pages, null, enabled: false, autoSize: true), Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(1)", "SET 1 Enabled bool(0)",
            }));
        }

        [Test]
        public void Index_IsSentAfterThePages_AndAgainWhenThePageCountChanges()
        {
            var ch = Channel.Create(1);
            var first = Frame(Pages(3), ch);
            Assert.That(Values(first), Is.EqualTo(new[] { SetValue(1) }));
            Assert.That(Array.IndexOf(first, SetValue(1)), Is.GreaterThan(Array.FindLastIndex(first, c => c.StartsWith("REPARENT ", StringComparison.Ordinal))));

            Assert.That(Frame(Pages(3), ch), Is.Empty);
            var more = Frame(Pages(4), ch);
            Assert.That(Values(more), Is.EqualTo(new[] { SetValue(1) }));
            Assert.That(Array.IndexOf(more, SetValue(1)), Is.GreaterThan(Array.FindLastIndex(more, c => c.StartsWith("REPARENT ", StringComparison.Ordinal))));
        }

        [Test]
        public void Index_IsClampedToThePages_MinusOneWithout_TheChannelKeepsItsValue()
        {
            var ch = Channel.Create(9);
            var pages = Pages(3);
            Frame(out int value, pages, ch);
            Assert.That((value, ch.Value), Is.EqualTo((2, 9)));

            ch.Value = -4;
            Frame(out value, pages, ch);
            Assert.That((value, ch.Value), Is.EqualTo((0, -4)));

            ch.Value = 1;
            var cmds = Frame(out value, Spread<IElement?>.Empty, ch);
            Assert.That((value, ch.Value), Is.EqualTo((-1, 1)));
            Assert.That(Values(cmds), Is.EqualTo(new[] { SetValue(-1) }));

            Frame(out value, Pages(4), ch);
            Assert.That(value, Is.EqualTo(1));
        }

        [Test]
        public void PushAndPop_FromThePatch_AreValueChanges()
        {
            var ch = Channel.Create(0);
            var pages = Pages(3);
            Frame(out int value, pages, ch);
            Assert.That(value, Is.EqualTo(0));

            ch.Value = 2;
            Assert.That(Frame(out value, pages, ch), Is.EqualTo(new[] { SetValue(2) }), "push");
            ch.Value = 0;
            Assert.That(Frame(out value, pages, ch), Is.EqualTo(new[] { SetValue(0) }), "pop");
            Assert.That(value, Is.EqualTo(0));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(1);
            var pages = Pages(3);
            for (int i = 0; i < 100; i++) Update(out _, pages, ch);
            Assert.That(Allocations.Fewest(() => Update(out _, pages, ch)), Is.EqualTo(0));
        }
    }
}