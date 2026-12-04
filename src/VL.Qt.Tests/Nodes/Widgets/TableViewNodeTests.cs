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
    /// TableView node and the two header views: what they add to the ListView path (columns and their widths, the row height, the link
    /// key, the cell slots with their column) and that the shared parts work through them: the row model as SET_MODEL, the cell
    /// instances with Is Current and Is Selected, the user's changes back into the channels (the current column as well), On
    /// Activated and the Item output into Items Channel. The shared parts themselves are tested with <see cref="ListViewNodeTests"/>.
    /// </summary>
    public class TableViewNodeTests
    {
        /// <summary>Stands in for the patched cell: records what it got; <see cref="Change"/> replaces its Item output.</summary>
        private sealed class Cell : ITableViewDelegate<int>
        {
            public int Index = -1, Column = -1;
            public bool IsCurrent, IsSelected;
            public Func<int, int>? Change;
            public bool Remove;

            public IElement? Update(int item, int index, int column, bool isCurrent, bool isSelected, out int changedItem, out bool remove)
            {
                remove = Remove;
                Index = index;
                Column = column;
                IsCurrent = isCurrent;
                IsSelected = isSelected;
                changedItem = Change?.Invoke(item) ?? default;
                return null;
            }
        }

        private TableViewNode<int> _node = null!;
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
            _node = new TableViewNode<int>(new RecordingMessages().Errors, () =>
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

        private IElement Update(Spread<int> items, out int activated, int columns = 3, Spread<float>? widths = null, float rowHeight = 0.4f,
            IChannel<int>? current = null, IChannel<int>? currentColumn = null, SelectionMode mode = SelectionMode.Single,
            IChannel<Spread<int>>? selection = null, IChannel<Spread<int>>? itemsChannel = null)
            => _node.Update(items, new Vector2(4, 3), Matrix.Identity, RectangleAnchor.TopLeft, columns, widths ?? Spread<float>.Empty, rowHeight, current,
                currentColumn, mode, selection, itemsChannel, 1, false, null, null, out _, out activated, out _removed, out _, out _);

        private string[] Frame(Spread<int> items, int columns = 3, Spread<float>? widths = null, float rowHeight = 0.4f)
        {
            _sink.Clear();
            _reconciler.Update((Element)Update(items, out _, columns, widths, rowHeight), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private static Spread<int> Range(int start, int count) => Enumerable.Range(start, count).ToSpread();

        /// <summary>QtNative reports slots 0..n-1 showing the cells of row i / n columns, column i % columns.</summary>
        private void Slots(int n, int columns = 3)
        {
            var poll = new FeedbackRouterTests.Poll();
            for (int i = 0; i < n; i++)
            {
                poll.Add(Protocol.EventId.ViewSlotColumn, _handle, I32(i, i % columns));
                poll.Add(Protocol.EventId.ViewSlot, _handle, I32(i, i / columns));
            }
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
        public void Create_SendsColumnsWidthsRowHeightLinkAndModel()
        {
            var commands = Frame(Range(0, 100), 3, new[] { 2f, 1f }.ToSpread());
            var link = ((TableView)Update(Range(0, 100), out _)).LinkKey;
            Assert.That(link, Is.GreaterThan(0));
            Assert.That(commands, Does.Contain($"SET 1 ViewLink i32({link})").And.Contain("SET 1 ColumnCount i32(3)")
                .And.Contain("SET 1 ColumnWidths f32array(200,100,150)").And.Contain("SET 1 RowHeight f32(40)").And.Contain("MODEL 1 Reset(100)"));
            Assert.That(commands.Where(c => c.Contains("Selection") || c.Contains(" Value ") || c.Contains("CurrentColumn")), Is.Empty);
        }

        [Test]
        public void ColumnWidths_MissingAndInvalidEntriesGetTheDefault_ChangesAreSent()
        {
            Frame(Range(0, 10), 3, new[] { -1f, 0.5f }.ToSpread());
            Assert.That(Frame(Range(0, 10), 3, new[] { -1f, 0.5f }.ToSpread()), Is.Empty);
            Assert.That(Frame(Range(0, 10), 3, new[] { 1f, 0.5f }.ToSpread()), Is.EqualTo(new[] { "SET 1 ColumnWidths f32array(100,50,150)" }));
            Assert.That(Frame(Range(0, 10), 2, new[] { 1f, 0.5f }.ToSpread()), Is.EqualTo(new[] { "SET 1 ColumnCount i32(2)", "SET 1 ColumnWidths f32array(100,50)" }));
        }

        [Test]
        public void RowHeight_ChangeIsSent()
        {
            Frame(Range(0, 10));
            Assert.That(Frame(Range(0, 10), rowHeight: 0.5f), Is.EqualTo(new[] { "SET 1 RowHeight f32(50)" }));
        }

        [Test]
        public void LinkKey_IsOnePerNode()
        {
            var a = ((TableView)Update(Range(0, 1), out _)).LinkKey;
            var b = ((TableView)Update(Range(0, 2), out _)).LinkKey;
            using var other = new TableViewNode<int>(new RecordingMessages().Errors, () => new Cell());
            var c = ((TableView)other.Update(Range(0, 1), new Vector2(4, 3), Matrix.Identity, RectangleAnchor.TopLeft, 1, Spread<float>.Empty, 0.4f, null, null,
                SelectionMode.Single, null, null, 1, false, null, null, out _, out _, out _, out _, out _)).LinkKey;
            Assert.That(a, Is.EqualTo(b));
            Assert.That(c, Is.Not.EqualTo(a));
        }

        [Test]
        public void SlotsGetInstances_WithTheirColumnAndTheStateOfTheCell()
        {
            var current = Channel.Create(1);
            var currentColumn = Channel.Create(1);
            var selection = Channel.Create(new[] { 2 }.ToSpread());
            Slots(9);
            Update(Range(0, 10), out _, current: current, currentColumn: currentColumn, selection: selection);
            var cell = _cells.ToDictionary(c => (c.Index, c.Column));
            Assert.That(_cells, Has.Count.EqualTo(9));
            Assert.That(cell[(1, 1)].IsCurrent, "the current cell");
            Assert.That(!cell[(1, 0)].IsCurrent && !cell[(1, 2)].IsCurrent, "others of the current row");
            Assert.That(cell[(2, 0)].IsSelected && cell[(2, 2)].IsSelected && !cell[(2, 1)].IsCurrent, "the selected row, every column");
            Assert.That(!cell[(0, 0)].IsSelected, "an unselected row");
        }

        [Test]
        public void WithoutACurrentColumn_TheWholeCurrentRowIsCurrent()
        {
            Slots(6);
            Update(Range(0, 10), out _, current: Channel.Create(1));
            Assert.That(_cells.Where(c => c.Index == 1).All(c => c.IsCurrent) && _cells.Where(c => c.Index == 0).All(c => !c.IsCurrent));
        }

        [Test]
        public void ASlotBeyondTheColumns_DoesNotRun()
        {
            Slots(6);
            Update(Range(0, 10), out _, columns: 2);
            Assert.That(_cells.Where(c => c.Column == 2), Is.Empty);
        }

        [Test]
        public void SlotContents_AreTheChildren_SlotRowsAndColumnsFollowTheSlots()
        {
            Slots(6);
            var table = (TableView)Update(Range(0, 10), out _);
            Assert.That(table.ChildItems, Has.Length.EqualTo(6));
            Assert.That(table.SlotRows.AsSpan().ToArray(), Is.EqualTo(new[] { 0, 0, 0, 1, 1, 1 }));
            Assert.That(table.SlotColumns.AsSpan().ToArray(), Is.EqualTo(new[] { 0, 1, 2, 0, 1, 2 }));
        }

        [Test]
        public void SlotRowsAndColumns_AreSentAfterTheChildren()
        {
            Frame(Range(0, 10));
            Slots(3);
            var commands = Frame(Range(0, 10));
            Assert.That(commands, Does.Contain("SET 1 SlotColumns ints(0,1,2)").And.Contain("SET 1 SlotRows ints(0,0,0)"));
        }

        [Test]
        public void UserCurrentColumn_GoesIntoTheChannel()
        {
            var column = Channel.Create(-1);
            Update(Range(0, 10), out _, currentColumn: column);
            _router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.ViewCurrentColumn, _handle, I32(2)).Bytes);
            var table = (TableView)Update(Range(0, 10), out _, currentColumn: column);
            Assert.That((column.Value, table.CurrentColumn), Is.EqualTo((2, 2)));
        }

        [Test]
        public void PatchCurrentColumn_IsSentAndOutOfRangeIsNone()
        {
            var column = Channel.Create(1);
            _sink.Clear();
            _reconciler.Update((Element)Update(Range(0, 10), out _, currentColumn: column), SpaceMapping.Default);
            Assert.That(_sink.Commands, Does.Contain("SET 1 CurrentColumn i32(1)"));
            column.Value = 7;
            Assert.That(((TableView)Update(Range(0, 10), out _, currentColumn: column)).CurrentColumn, Is.EqualTo(-1));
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
        public void ChangedItemOutput_WrittenAtItsRow_AnyColumn()
        {
            var items = Channel.Create(Range(0, 10));
            Slots(6);
            Update(items.Value, out _, itemsChannel: items);
            Update(items.Value, out _, itemsChannel: items);
            _cells.Single(c => c.Index == 1 && c.Column == 2).Change = _ => 101;
            Update(items.Value, out _, itemsChannel: items);
            Assert.That(items.Value, Is.EqualTo(new[] { 0, 101, 2, 3, 4, 5, 6, 7, 8, 9 }));
        }

        [Test]
        public void InsertAtTheHead_InsertEdit_SameItemsSendNothing()
        {
            Frame(Range(0, 100));
            Assert.That(Frame(Range(-1, 101)), Is.EqualTo(new[] { "MODEL 1 Insert(0,1)" }));
            Assert.That(Frame(Range(-1, 101)), Is.Empty);
        }

        [Test]
        public void Remove_AnyCellOfARow_RemovesTheRowOnce()
        {
            var items = Channel.Create(Range(0, 6));
            Slots(9);
            Update(items.Value, out _, itemsChannel: items);
            _cells[3].Remove = true;
            _cells[4].Remove = true;
            Update(items.Value, out _, itemsChannel: items);
            Assert.That(_removed, Is.EqualTo(new[] { 1 }));
            Assert.That(items.Value, Is.EqualTo(new[] { 0, 2, 3, 4, 5 }));
        }
    }
}
