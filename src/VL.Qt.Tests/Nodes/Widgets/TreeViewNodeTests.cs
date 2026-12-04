using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>
    /// TreeView node: the outline as SET_MODEL with depths (reset with all depths on create, item edits with the depths of the rows
    /// they bring, a reset when only depths change), Row Height and Indentation, the Expanded channel both ways and moved through the
    /// edits, and the tree inlay inputs (Depth, Is Expanded, Has Children). The shared ListView parts are tested with
    /// <see cref="ListViewNodeTests"/>; the outline itself with <see cref="TreeOutlineTests"/>.
    /// </summary>
    public class TreeViewNodeTests
    {
        /// <summary>Stands in for the patched row: records what it got.</summary>
        private sealed class Row : ITreeViewDelegate<int>
        {
            public int Index = -1, Depth = -1;
            public bool IsExpanded, HasChildren, Remove;

            public IElement? Update(int item, int index, bool isCurrent, bool isSelected, int depth, bool isExpanded, bool hasChildren,
                out int changedItem, out bool remove)
            {
                remove = Remove;
                Index = index;
                Depth = depth;
                IsExpanded = isExpanded;
                HasChildren = hasChildren;
                changedItem = default;
                return null;
            }
        }

        private TreeViewNode<int> _node = null!;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;
        private FeedbackRouter _router = null!;
        private uint _handle;
        private readonly List<Row> _rows = new();
        private Spread<int> _removed = Spread<int>.Empty;

        [SetUp]
        public void SetUp()
        {
            _rows.Clear();
            _node = new TreeViewNode<int>(new RecordingMessages().Errors, () =>
            {
                var r = new Row();
                _rows.Add(r);
                return r;
            });
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
            _router = new FeedbackRouter();
            _handle = _router.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private IElement Update(Spread<int> items, Spread<int> depth, IChannel<Spread<int>>? expanded = null, float indentation = 0.2f,
            IChannel<Spread<int>>? itemsChannel = null, IChannel<Spread<int>>? depthChannel = null)
            => _node.Update(items, depth, new Vector2(4, 3), Matrix.Identity, RectangleAnchor.TopLeft, 0.4f, indentation, null,
                SelectionMode.Single, null, expanded, itemsChannel, depthChannel, 1, false, null, null, null, out _, out _, out _removed, out _, out _);

        private string[] Frame(Spread<int> items, Spread<int> depth, IChannel<Spread<int>>? expanded = null, float indentation = 0.2f)
        {
            _sink.Clear();
            _reconciler.Update((Element)Update(items, depth, expanded, indentation), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private static Spread<int> S(params int[] values) => values.ToSpread();

        private void Slots(int n)
        {
            var poll = new FeedbackRouterTests.Poll();
            for (int i = 0; i < n; i++)
                poll.Add(Protocol.EventId.ViewSlot, _handle, I32(i, i));
            _router.Dispatch(poll.Bytes);
        }

        private static byte[] I32(params int[] values)
        {
            var b = new byte[4 * values.Length];
            for (int i = 0; i < values.Length; i++)
                BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(4 * i), values[i]);
            return b;
        }

        [Test]
        public void Create_SendsResetWithAllDepths_RowHeightAndIndentation()
        {
            var commands = Frame(S(10, 11, 12, 13), S(0, 1, 1, 0));
            Assert.That(commands, Does.Contain("MODEL 1 Reset(4) depths 0,1,1,0")
                .And.Contain("SET 1 RowHeight f32(40)").And.Contain("SET 1 Indentation f32(20)"));
            Assert.That(commands.Where(c => c.Contains("Expanded")), Is.Empty);
        }

        [Test]
        public void InsertedItems_EditWithTheirDepths_SameOutlineSendsNothing()
        {
            Frame(S(10, 11, 12), S(0, 1, 0));
            Assert.That(Frame(S(10, 11, 20, 21, 12), S(0, 1, 1, 2, 0)), Is.EqualTo(new[] { "MODEL 1 Insert(2,2) depths 1,2" }));
            Assert.That(Frame(S(10, 11, 20, 21, 12), S(0, 1, 1, 2, 0)), Is.Empty);
        }

        [Test]
        public void DepthChangeAlone_ResetsWithAllDepths()
        {
            Frame(S(10, 11, 12), S(0, 1, 0));
            Assert.That(Frame(S(10, 11, 12), S(0, 1, 1)), Is.EqualTo(new[] { "MODEL 1 Reset(3) depths 0,1,1" }));
        }

        [Test]
        public void Indentation_ChangeIsSent()
        {
            Frame(S(1), S(0));
            Assert.That(Frame(S(1), S(0), indentation: 0.5f), Is.EqualTo(new[] { "SET 1 Indentation f32(50)" }));
        }

        [Test]
        public void ExpandedChannel_IsSent_AndMovedByAnInsertInFront()
        {
            var expanded = Channel.Create(S(1));
            Assert.That(Frame(S(10, 11, 12), S(0, 0, 1), expanded), Does.Contain("SET 1 Expanded ints(1)"));
            var commands = Frame(S(9, 10, 11, 12), S(0, 0, 0, 1), expanded);
            Assert.That(commands, Is.EqualTo(new[] { "MODEL 1 Insert(0,1) depths 0", "SET 1 Expanded ints(2)" }));
            Assert.That(expanded.Value, Is.EqualTo(S(2)));
        }

        [Test]
        public void UserExpanded_GoesIntoTheChannel()
        {
            var expanded = Channel.Create(Spread<int>.Empty);
            Update(S(10, 11, 12), S(0, 1, 0), expanded);
            _router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.ViewExpanded, _handle, I32(0)).Bytes);
            Update(S(10, 11, 12), S(0, 1, 0), expanded);
            Assert.That(expanded.Value, Is.EqualTo(S(0)));
        }

        [Test]
        public void Rows_GetDepthExpandedAndHasChildren()
        {
            var expanded = Channel.Create(S(0, 2));
            Slots(3);
            Update(S(10, 11, 12), S(0, 1, 0), expanded);
            var byRow = _rows.ToDictionary(r => r.Index);
            Assert.That((byRow[0].Depth, byRow[0].HasChildren, byRow[0].IsExpanded), Is.EqualTo((0, true, true)));
            Assert.That((byRow[1].Depth, byRow[1].HasChildren, byRow[1].IsExpanded), Is.EqualTo((1, false, false)));
            // Expanded without children: kept in the channel, not shown as expanded.
            Assert.That((byRow[2].Depth, byRow[2].HasChildren, byRow[2].IsExpanded), Is.EqualTo((0, false, false)));
        }

        [Test]
        public void Element_IsATreeView_WithItsSlots()
        {
            Slots(2);
            var tree = (TreeView)Update(S(1, 2, 3), S(0, 1, 1));
            Assert.That(tree.ChildItems, Has.Length.EqualTo(2));
            Assert.That(tree.Depths.AsSpan().ToArray(), Is.EqualTo(new[] { 0, 1, 1 }));
        }

        [Test]
        public void Remove_TakesTheRowAndItsSubtreeOutOfItemsAndDepthChannels()
        {
            var items = Channel.Create(S(10, 11, 12, 13, 14));
            var depth = Channel.Create(S(0, 1, 2, 1, 0));
            Slots(5);
            Update(items.Value, depth.Value, itemsChannel: items, depthChannel: depth);
            _rows[1].Remove = true;
            Update(items.Value, depth.Value, itemsChannel: items, depthChannel: depth);
            Assert.That(_removed, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(items.Value, Is.EqualTo(new[] { 10, 13, 14 }));
            Assert.That(depth.Value, Is.EqualTo(new[] { 0, 1, 0 }));
        }

        [Test]
        public void Remove_WithoutDepthChannel_OnlyReports()
        {
            var items = Channel.Create(S(10, 11, 12, 13, 14));
            var start = items.Value;
            Slots(5);
            Update(items.Value, S(0, 1, 2, 1, 0), itemsChannel: items);
            _rows[0].Remove = true;
            Update(items.Value, S(0, 1, 2, 1, 0), itemsChannel: items);
            Assert.That(_removed, Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(items.Value, Is.SameAs(start));
        }

        [Test]
        public void Remove_ALeaf_RemovesOnlyIt()
        {
            var items = Channel.Create(S(10, 11, 12, 13));
            var depth = Channel.Create(S(0, 1, 1, 0));
            Slots(4);
            Update(items.Value, depth.Value, itemsChannel: items, depthChannel: depth);
            _rows[2].Remove = true;
            Update(items.Value, depth.Value, itemsChannel: items, depthChannel: depth);
            Assert.That(_removed, Is.EqualTo(new[] { 2 }));
            Assert.That(items.Value, Is.EqualTo(new[] { 10, 11, 13 }));
            Assert.That(depth.Value, Is.EqualTo(new[] { 0, 1, 0 }));
        }
    }
}
