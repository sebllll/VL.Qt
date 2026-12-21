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
    /// ListView node: the row model as SET_MODEL (reset on create, edits after), no work for the same items, Row Height; the way
    /// back: Current Index, Selection Mode and Selection (channels, user changes, moved through edits), On Activated, the inlay's
    /// Is Current, Is Selected and its Item output into Items Channel.
    /// </summary>
    public class ListViewNodeTests
    {
        /// <summary>Stands in for the patched row: records what it got; <see cref="Change"/> replaces its Item output.</summary>
        private sealed class Row : IItemViewDelegate<int>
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

        private ListViewNode<int> _node = null!;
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
            _node = new ListViewNode<int>(new RecordingMessages().Errors, () =>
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

        private IElement Update(Spread<int> items, float rowHeight = 0.4f, IChannel<int>? current = null,
            SelectionMode mode = SelectionMode.Single, IChannel<Spread<int>>? selection = null, IChannel<Spread<int>>? itemsChannel = null)
            => Update(items, out _, rowHeight, current, mode, selection, itemsChannel);

        private IElement Update(Spread<int> items, out int activated, float rowHeight = 0.4f, IChannel<int>? current = null,
            SelectionMode mode = SelectionMode.Single, IChannel<Spread<int>>? selection = null, IChannel<Spread<int>>? itemsChannel = null)
            => _node.Update(items, new Vector2(4, 3), Matrix.Identity, RectangleAnchor.TopLeft, rowHeight, current, mode, selection,
                itemsChannel, 1, false, null, null, out _, out activated, out _removed, out _, out _);

        private string[] Frame(Spread<int> items, float rowHeight = 0.4f, IChannel<int>? current = null,
            SelectionMode mode = SelectionMode.Single, IChannel<Spread<int>>? selection = null)
        {
            _sink.Clear();
            _reconciler.Update((Element)Update(items, rowHeight, current, mode, selection), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private static Spread<int> Range(int start, int count) => Enumerable.Range(start, count).ToSpread();

        /// <summary>QtNative reports slots 0..n-1 showing rows 0..n-1.</summary>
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

        private void UserCurrent(int row) => _router.Dispatch(new FeedbackRouterTests.Poll().ValueI32(_handle, row).Bytes);
        private void UserSelection(params int[] rows) => _router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.ViewSelection, _handle, I32(rows)).Bytes);
        private void UserActivated(int row) => _router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.ViewActivated, _handle, I32(row)).Bytes);

        [Test]
        public void Create_ResetsToTheItemCount() => Assert.That(Frame(Range(0, 100)), Does.Contain("MODEL 1 Reset(100)"));

        [Test]
        public void InsertAtTheHead_InsertEdit()
        {
            Frame(Range(0, 100));
            Assert.That(Frame(Range(-1, 101)), Is.EqualTo(new[] { "MODEL 1 Insert(0,1)" }));
        }

        [Test]
        public void SameItemsInANewSpread_SendsNothing()
        {
            Frame(Range(0, 100));
            Assert.That(Frame(Range(0, 100)), Is.Empty);
        }

        [Test]
        public void ChangedItemInPlace_SendsNoModel()
        {
            var items = Range(0, 10).ToArray();
            Frame(items.ToSpread());
            items[4] = 99;
            Assert.That(Frame(items.ToSpread()), Is.Empty);
        }

        [Test]
        public void SameOrSameContentSpread_AllocatesNothing()
        {
            var a = Range(0, 1000);
            var b = Range(0, 1000);
            for (int i = 0; i < 10; i++)
                Update(i % 2 == 0 ? a : b);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                Update(i % 2 == 0 ? a : b);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(100));
        }

        [Test]
        public void RowHeightZero_IsSent()
        {
            Frame(Range(0, 10));
            Assert.That(Frame(Range(0, 10), 0), Is.EqualTo(new[] { "SET 1 RowHeight f32(0)" }));
        }

        [Test]
        public void Create_SendsModeCurrentAndSelectionOnlyIfNotDefault()
        {
            var commands = Frame(Range(0, 10));
            Assert.That(commands.Where(c => c.Contains("Selection") || c.Contains(" Value ")), Is.Empty);
        }

        [Test]
        public void PatchSetsCurrentModeAndSelection_SentAfterTheModel()
        {
            var current = Channel.Create(-1);
            var selection = Channel.Create(Spread<int>.Empty);
            Frame(Range(0, 10), current: current, selection: selection);
            current.Value = 3;
            selection.Value = new[] { 1, 2 }.ToSpread();
            Assert.That(Frame(Range(-1, 11), current: current, mode: SelectionMode.Extended, selection: selection), Is.EqualTo(new[]
            {
                "SET 1 SelectionMode i32(3)", "MODEL 1 Insert(0,1)", "SET 1 Value i32(3)", "SET 1 Selection ints(1,2)",
            }));
        }

        [Test]
        public void UserCurrent_WrittenIntoTheChannelWithoutEcho()
        {
            var current = Channel.Create(-1);
            Frame(Range(0, 10), current: current);
            UserCurrent(4);
            Assert.That(Frame(Range(0, 10), current: current), Is.EqualTo(new[] { "SET 1 Value i32(4)" }));
            Assert.That(current.Value, Is.EqualTo(4));
        }

        [Test]
        public void UserWinsOverThePatchInTheSameFrame()
        {
            var current = Channel.Create(-1);
            var selection = Channel.Create(Spread<int>.Empty);
            Frame(Range(0, 10), current: current, selection: selection);
            current.Value = 7;
            selection.Value = new[] { 7 }.ToSpread();
            UserCurrent(2);
            UserSelection(2, 3);
            Frame(Range(0, 10), current: current, selection: selection);
            Assert.That(current.Value, Is.EqualTo(2));
            Assert.That(selection.Value, Is.EqualTo(new[] { 2, 3 }));
        }

        [Test]
        public void InsertInFront_MovesCurrentAndSelectionAlong()
        {
            var current = Channel.Create(5);
            var selection = Channel.Create(new[] { 1, 5, 8 }.ToSpread());
            Frame(Range(0, 10), current: current, selection: selection);
            // two items in at 3, the item at 1 stays; the native selection model moves the rows the same way, so nothing is sent
            // but the moved values
            var items = Range(0, 3).Concat(new[] { 100, 101 }).Concat(Range(3, 7)).ToSpread();
            var commands = Frame(items, current: current, selection: selection);
            Assert.That(current.Value, Is.EqualTo(7));
            Assert.That(selection.Value, Is.EqualTo(new[] { 1, 7, 10 }));
            Assert.That(commands, Is.EqualTo(new[] { "MODEL 1 Insert(3,2)", "SET 1 Value i32(7)", "SET 1 Selection ints(1,7,10)" }));
        }

        [Test]
        public void RemovedRow_DropsItFromCurrentAndSelection()
        {
            var current = Channel.Create(4);
            var selection = Channel.Create(new[] { 4, 6 }.ToSpread());
            Frame(Range(0, 10), current: current, selection: selection);
            Frame(Range(0, 4).Concat(Range(5, 5)).ToSpread(), current: current, selection: selection);
            Assert.That(current.Value, Is.EqualTo(-1));
            Assert.That(selection.Value, Is.EqualTo(new[] { 5 }));
        }

        [Test]
        public void PatchChangeInAnEditFrame_IsNotMoved()
        {
            var current = Channel.Create(2);
            Frame(Range(0, 10), current: current);
            current.Value = 6; // refers to the new items
            Frame(Range(-1, 11), current: current);
            Assert.That(current.Value, Is.EqualTo(6));
        }

        [Test]
        public void CurrentOutsideTheItems_ShownAsNoneChannelKept()
        {
            var current = Channel.Create(20);
            Assert.That(Frame(Range(0, 10), current: current), Has.None.Contains("Value"));
            Assert.That(current.Value, Is.EqualTo(20));
        }

        [TestCase(5, 2, 7, TestName = "MoveIndex_Insert_InFront")]
        [TestCase(1, 2, 1, TestName = "MoveIndex_Insert_Behind")]
        public void MoveIndex_Insert(int index, int count, int expected)
            => Assert.That(ViewSelection.MoveIndex(index, new[] { ModelEdit.Insert(3, count) }), Is.EqualTo(expected));

        [Test]
        public void MoveIndex_Move()
        {
            // rows 2..3 go to 6..7: row 2 -> 6, row 4 -> 2, row 7 -> 5, row 8 stays
            var move = new[] { ModelEdit.Move(2, 6, 2) };
            Assert.That(new[] { 2, 3, 4, 7, 8, 0 }.Select(i => ViewSelection.MoveIndex(i, move)), Is.EqualTo(new[] { 6, 7, 2, 5, 8, 0 }));
        }

        [Test]
        public void MoveIndex_ResetKeepsRowsBelowTheCount()
            => Assert.That(new[] { 2, 7 }.Select(i => ViewSelection.MoveIndex(i, new[] { ModelEdit.Reset(5) })), Is.EqualTo(new[] { 2, -1 }));

        [Test]
        public void Inlay_GetsIsCurrentAndIsSelected()
        {
            var current = Channel.Create(1);
            var selection = Channel.Create(new[] { 2 }.ToSpread());
            Slots(4);
            Frame(Range(0, 10), current: current, selection: selection);
            var byRow = _rows.ToDictionary(r => r.Index);
            Assert.That(byRow[1].IsCurrent && !byRow[1].IsSelected, "row 1 current");
            Assert.That(byRow[2].IsSelected && !byRow[2].IsCurrent, "row 2 selected");
            Assert.That(!byRow[0].IsCurrent && !byRow[0].IsSelected, "row 0 neither");
        }

        [Test]
        public void Activated_IsAPulseOfTheRow()
        {
            Update(Range(0, 10));
            UserActivated(3);
            Update(Range(0, 10), out int first);
            Update(Range(0, 10), out int second);
            Assert.That((first, second), Is.EqualTo((3, -1)));
        }

        [Test]
        public void ChangedItemOutput_WrittenAtItsIndex()
        {
            var items = Channel.Create(Range(0, 10));
            Slots(3);
            Update(items.Value, itemsChannel: items);
            Update(items.Value, itemsChannel: items);
            _rows.Single(r => r.Index == 1).Change = _ => 101;
            Update(items.Value, itemsChannel: items);
            Assert.That(items.Value, Is.EqualTo(new[] { 0, 101, 2, 3, 4, 5, 6, 7, 8, 9 }));
            // the next frame shows the new item: the output equals it, nothing more is written
            var written = items.Value;
            Update(items.Value, itemsChannel: items);
            Assert.That(items.Value, Is.SameAs(written));
        }

        [Test]
        public void UnpatchedItemOutput_WritesNothing()
        {
            var items = Channel.Create(Range(0, 10));
            var start = items.Value;
            Slots(3);
            for (int i = 0; i < 3; i++)
                Update(items.Value, itemsChannel: items);
            Assert.That(items.Value, Is.SameAs(start));
        }

        [Test]
        public void Remove_RisingEdge_TakesTheRowOutOfItemsChannelAndReportsIt()
        {
            var items = Channel.Create(Range(0, 10));
            Slots(4);
            Update(items.Value, itemsChannel: items);
            _rows.Single(r => r.Index == 1).Remove = true;
            Update(items.Value, itemsChannel: items);
            Assert.That(_removed, Is.EqualTo(new[] { 1 }));
            Assert.That(items.Value, Is.EqualTo(new[] { 0, 2, 3, 4, 5, 6, 7, 8, 9 }));
        }

        [Test]
        public void Remove_StaysTrue_DoesNotRepeat_FallsAndRisesAgain()
        {
            var items = Channel.Create(Range(0, 10));
            Slots(4);
            Update(items.Value, itemsChannel: items);
            var row = _rows.Single(r => r.Index == 1);
            row.Remove = true;
            Update(items.Value, itemsChannel: items);
            Update(items.Value, itemsChannel: items);
            Assert.That(_removed.Count, Is.EqualTo(0));
            Assert.That(items.Value.Count, Is.EqualTo(9));
            row.Remove = false;
            Update(items.Value, itemsChannel: items);
            row.Remove = true;
            Update(items.Value, itemsChannel: items);
            Assert.That(_removed, Is.EqualTo(new[] { 1 }));
            Assert.That(items.Value, Is.EqualTo(new[] { 0, 3, 4, 5, 6, 7, 8, 9 }));
        }

        [Test]
        public void Remove_WithoutItemsChannel_OnlyReports()
        {
            Slots(4);
            Update(Range(0, 10));
            _rows.Single(r => r.Index == 2).Remove = true;
            Update(Range(0, 10));
            Assert.That(_removed, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void Remove_TwoRowsInOneFrame_AreReportedAscending()
        {
            var items = Channel.Create(Range(0, 10));
            Slots(4);
            Update(items.Value, itemsChannel: items);
            _rows.Single(r => r.Index == 2).Remove = true;
            _rows.Single(r => r.Index == 0).Remove = true;
            Update(items.Value, itemsChannel: items);
            Assert.That(_removed, Is.EqualTo(new[] { 0, 2 }));
            Assert.That(items.Value, Is.EqualTo(new[] { 1, 3, 4, 5, 6, 7, 8, 9 }));
        }

        [Test]
        public void Remove_TogetherWithAChangedItem_WritesBoth()
        {
            var items = Channel.Create(Range(0, 6));
            Slots(4);
            Update(items.Value, itemsChannel: items);
            Update(items.Value, itemsChannel: items);
            _rows.Single(r => r.Index == 3).Change = _ => 103;
            _rows.Single(r => r.Index == 1).Remove = true;
            Update(items.Value, itemsChannel: items);
            Assert.That(items.Value, Is.EqualTo(new[] { 0, 2, 103, 4, 5 }));
        }

        [Test]
        public void NoRemoval_ReportsTheEmptySpread()
        {
            Slots(3);
            Update(Range(0, 10));
            Update(Range(0, 10));
            Assert.That(_removed, Is.SameAs(Spread<int>.Empty));
        }

        [Test]
        public void Remove_MovesCurrentAndSelectionDownBehindTheRow()
        {
            var items = Channel.Create(Range(0, 10));
            var current = Channel.Create(5);
            var selection = Channel.Create(new[] { 1, 5, 8 }.ToSpread());
            Slots(4);
            Update(items.Value, current: current, selection: selection, itemsChannel: items);
            _rows.Single(r => r.Index == 1).Remove = true;
            Update(items.Value, current: current, selection: selection, itemsChannel: items);
            // the next frame brings the new Items: the removed row drops out, the ones behind it move down
            Update(items.Value, current: current, selection: selection, itemsChannel: items);
            Assert.That(current.Value, Is.EqualTo(4));
            Assert.That(selection.Value, Is.EqualTo(new[] { 4, 7 }));
        }
    }
}
