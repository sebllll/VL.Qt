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
    /// GridView node: what it adds to the ListView path (Cell Size and Flow as properties, none sent for the defaults) and that the
    /// shared parts work through it: the row model as SET_MODEL, the slots with their delegate instances, Is Current, Is Selected,
    /// the user's changes back into the channels, On Activated and the Item output into Items Channel. The shared parts themselves
    /// are tested with <see cref="ListViewNodeTests"/>, <see cref="ListModelDiffTests"/>.
    /// </summary>
    public class GridViewNodeTests
    {
        /// <summary>Stands in for the patched cell: records what it got; <see cref="Change"/> replaces its Item output.</summary>
        private sealed class Cell : IItemViewDelegate<int>
        {
            public int Index = -1;
            public bool IsCurrent, IsSelected;
            public Func<int, int>? Change;
            public bool Remove;

            public IElement? Update(int item, int index, bool isCurrent, bool isSelected, out int changedItem, out bool remove)
            {
                remove = Remove;
                Index = index;
                IsCurrent = isCurrent;
                IsSelected = isSelected;
                changedItem = Change?.Invoke(item) ?? default;
                return null;
            }
        }

        private GridViewNode<int> _node = null!;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;
        private FeedbackRouter _router = null!;
        private uint _handle;
        private readonly List<Cell> _cells = new();
        private Spread<int> _removed = Spread<int>.Empty;

        [SetUp]
        public void SetUp()
        {
            _cells.Clear();
            _node = new GridViewNode<int>(new RecordingMessages().Errors, () =>
            {
                var c = new Cell();
                _cells.Add(c);
                return c;
            });
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
            _router = new FeedbackRouter();
            _handle = _router.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private IElement Update(Spread<int> items, out int activated, Vector2? cellSize = null, FlowDirection flow = FlowDirection.LeftToRight,
            IChannel<int>? current = null, SelectionMode mode = SelectionMode.Single, IChannel<Spread<int>>? selection = null,
            IChannel<Spread<int>>? itemsChannel = null)
            => _node.Update(items, new Vector2(4, 3), Matrix.Identity, RectangleAnchor.TopLeft, cellSize ?? new Vector2(1, 1), flow, current, mode,
                selection, itemsChannel, 1, false, null, null, out _, out activated, out _removed, out _, out _);

        private string[] Frame(Spread<int> items, Vector2? cellSize = null, FlowDirection flow = FlowDirection.LeftToRight,
            IChannel<int>? current = null, SelectionMode mode = SelectionMode.Single, IChannel<Spread<int>>? selection = null)
        {
            _sink.Clear();
            _reconciler.Update((Element)Update(items, out _, cellSize, flow, current, mode, selection), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private static Spread<int> Range(int start, int count) => Enumerable.Range(start, count).ToSpread();

        /// <summary>QtNative reports slots 0..n-1 showing cells 0..n-1.</summary>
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
        public void Create_SendsCellSizeModelAndNothingForTheDefaults()
        {
            var commands = Frame(Range(0, 100));
            Assert.That(commands, Does.Contain("SET 1 CellSize vec2(100,100)").And.Contain("MODEL 1 Reset(100)"));
            Assert.That(commands.Where(c => c.Contains(" Flow ") || c.Contains("Selection") || c.Contains(" Value ")), Is.Empty);
        }

        [Test]
        public void CellSize_ChangeIsSent()
        {
            Frame(Range(0, 10));
            Assert.That(Frame(Range(0, 10), new Vector2(2, 1.5f)), Is.EqualTo(new[] { "SET 1 CellSize vec2(200,150)" }));
        }

        [Test]
        public void Flow_OnlyTopToBottomIsSentOnCreate_ChangesAfterwards()
        {
            Assert.That(Frame(Range(0, 10), flow: FlowDirection.TopToBottom), Does.Contain("SET 1 Flow i32(1)"));
            Assert.That(Frame(Range(0, 10), flow: FlowDirection.LeftToRight), Is.EqualTo(new[] { "SET 1 Flow i32(0)" }));
            Assert.That(Frame(Range(0, 10), flow: FlowDirection.LeftToRight), Is.Empty);
        }

        [Test]
        public void Create_WithTheDefaultFlow_SendsNoFlow()
            => Assert.That(Frame(Range(0, 10)).Where(c => c.Contains(" Flow ")), Is.Empty);

        [Test]
        public void InsertAtTheHead_InsertEdit_SameItemsSendNothing()
        {
            Frame(Range(0, 100));
            Assert.That(Frame(Range(-1, 101)), Is.EqualTo(new[] { "MODEL 1 Insert(0,1)" }));
            Assert.That(Frame(Range(-1, 101)), Is.Empty);
        }

        [Test]
        public void SlotsGetInstances_WithIsCurrentAndIsSelected()
        {
            var current = Channel.Create(1);
            var selection = Channel.Create(new[] { 2 }.ToSpread());
            Slots(4);
            Frame(Range(0, 10), current: current, selection: selection);
            var byCell = _cells.ToDictionary(c => c.Index);
            Assert.That(_cells, Has.Count.EqualTo(4));
            Assert.That(byCell[1].IsCurrent && !byCell[1].IsSelected, "cell 1 current");
            Assert.That(byCell[2].IsSelected && !byCell[2].IsCurrent, "cell 2 selected");
            Assert.That(!byCell[0].IsCurrent && !byCell[0].IsSelected, "cell 0 neither");
        }

        [Test]
        public void UserCurrentAndSelection_GoIntoTheChannelsActivatedIsAPulse()
        {
            var current = Channel.Create(-1);
            var selection = Channel.Create(Spread<int>.Empty);
            Update(Range(0, 10), out _, current: current, selection: selection);
            _router.Dispatch(new FeedbackRouterTests.Poll().ValueI32(_handle, 5).Bytes);
            _router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.ViewSelection, _handle, I32(5)).Bytes);
            _router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.ViewActivated, _handle, I32(5)).Bytes);
            Update(Range(0, 10), out int first, current: current, selection: selection);
            Update(Range(0, 10), out int second, current: current, selection: selection);
            Assert.That((current.Value, selection.Value, first, second), Is.EqualTo((5, new[] { 5 }.ToSpread(), 5, -1)));
        }

        [Test]
        public void ChangedItemOutput_WrittenAtItsIndex()
        {
            var items = Channel.Create(Range(0, 10));
            Slots(3);
            Update(items.Value, out _, itemsChannel: items);
            Update(items.Value, out _, itemsChannel: items);
            _cells.Single(c => c.Index == 1).Change = _ => 101;
            Update(items.Value, out _, itemsChannel: items);
            Assert.That(items.Value, Is.EqualTo(new[] { 0, 101, 2, 3, 4, 5, 6, 7, 8, 9 }));
        }

        [Test]
        public void SlotContents_AreTheChildren_SlotRowsFollowTheSlots()
        {
            Slots(3);
            var grid = (GridView)Update(Range(0, 10), out _);
            Assert.That(grid.ChildItems, Has.Length.EqualTo(3));
            Assert.That(grid.SlotRows.AsSpan().ToArray(), Is.EqualTo(new[] { 0, 1, 2 }));
        }

        [Test]
        public void Remove_TakesTheCellOutOfItemsChannelAndReportsIt()
        {
            var items = Channel.Create(Enumerable.Range(0, 10).ToSpread());
            Slots(4);
            Update(items.Value, out _, itemsChannel: items);
            _cells.Single(c => c.Index == 2).Remove = true;
            Update(items.Value, out _, itemsChannel: items);
            Assert.That(_removed, Is.EqualTo(new[] { 2 }));
            Assert.That(items.Value, Is.EqualTo(new[] { 0, 1, 3, 4, 5, 6, 7, 8, 9 }));
        }
    }
}
