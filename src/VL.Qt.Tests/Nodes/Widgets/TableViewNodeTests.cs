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
    /// TableView node: what it adds to the ListView path (columns and their widths, the row height, the link key, Selection Behavior,
    /// the cells of Items filling rows of Column Count) and that the shared parts work through it on cells: the cell model as
    /// SET_MODEL, the cell instances with Index, Row, Column, Is Current and Is Selected, the user's changes back into the channels,
    /// On Activated, the Item output into Items Channel and Remove taking the whole row. Which cells a tap selects per Selection
    /// Behavior is decided in QtNative (SmokeTest table-view). The shared parts themselves are tested with <see cref="ListViewNodeTests"/>.
    /// </summary>
    public class TableViewNodeTests
    {
        /// <summary>Stands in for the patched cell: records what it got; <see cref="Change"/> replaces its Item output.</summary>
        private sealed class Cell : ITableViewDelegate<int>
        {
            public int Item = -1, Index = -1, Row = -1, Column = -1;
            public bool IsCurrent, IsSelected;
            public Func<int, int>? Change;
            public bool Remove;

            public IElement? Update(int item, int index, int row, int column, bool isCurrent, bool isSelected, out int changedItem, out bool remove)
            {
                remove = Remove;
                Item = item;
                Index = index;
                Row = row;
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
            IChannel<int>? current = null, SelectionMode mode = SelectionMode.Single, SelectionBehavior behavior = SelectionBehavior.Cell,
            IChannel<Spread<int>>? selection = null, IChannel<Spread<int>>? itemsChannel = null)
            => _node.Update(items, new Vector2(4, 3), Matrix.Identity, RectangleAnchor.TopLeft, columns, widths ?? Spread<float>.Empty, rowHeight, current,
                mode, behavior, selection, itemsChannel, 1, false, null, null, out _, out activated, out _removed, out _, out _);

        private string[] Frame(Spread<int> items, int columns = 3, Spread<float>? widths = null, float rowHeight = 0.4f,
            SelectionBehavior behavior = SelectionBehavior.Cell)
        {
            _sink.Clear();
            _reconciler.Update((Element)Update(items, out _, columns, widths, rowHeight, behavior: behavior), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private static Spread<int> Range(int start, int count) => Enumerable.Range(start, count).ToSpread();

        /// <summary>QtNative reports slots 0..n-1 showing the cells 0..n-1 (the delegate of row r, column c reports r * columns + c).</summary>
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
        public void Create_SendsColumnsWidthsRowHeightLinkAndTheCellsAsModel()
        {
            var commands = Frame(Range(0, 100), 3, new[] { 2f, 1f }.ToSpread());
            var link = ((TableView)Update(Range(0, 100), out _)).LinkKey;
            Assert.That(link, Is.GreaterThan(0));
            Assert.That(commands, Does.Contain($"SET 1 ViewLink i32({link})").And.Contain("SET 1 ColumnCount i32(3)")
                .And.Contain("SET 1 ColumnWidths f32array(200,100,150)").And.Contain("SET 1 RowHeight f32(40)").And.Contain("MODEL 1 Reset(100)"));
            Assert.That(commands.Where(c => c.Contains("Selection") || c.Contains(" Value ")), Is.Empty, "defaults are not sent");
        }

        [Test]
        public void SelectionBehavior_IsSentWhenNotTheDefaultAndOnChange()
        {
            Assert.That(Frame(Range(0, 10), behavior: SelectionBehavior.Row | SelectionBehavior.Column), Does.Contain("SET 1 SelectionBehavior i32(6)"));
            Assert.That(Frame(Range(0, 10), behavior: SelectionBehavior.Row | SelectionBehavior.Column), Is.Empty);
            Assert.That(Frame(Range(0, 10), behavior: SelectionBehavior.Cell), Is.EqualTo(new[] { "SET 1 SelectionBehavior i32(1)" }));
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
            var c = ((TableView)other.Update(Range(0, 1), new Vector2(4, 3), Matrix.Identity, RectangleAnchor.TopLeft, 1, Spread<float>.Empty, 0.4f, null,
                SelectionMode.Single, SelectionBehavior.Cell, null, null, 1, false, null, null, out _, out _, out _, out _, out _)).LinkKey;
            Assert.That(a, Is.EqualTo(b));
            Assert.That(c, Is.Not.EqualTo(a));
        }

        [TestCase(10, 3, 4)]
        [TestCase(9, 3, 3)]
        [TestCase(0, 3, 0)]
        [TestCase(5, 0, 0)]
        public void Rows_AreTheCellsInRowsOfColumnCount_RoundedUp(int items, int columns, int rows)
            => Assert.That(((TableView)Update(Range(0, items), out _, columns)).Rows, Is.EqualTo(rows));

        [Test]
        public void Cells_GetTheirItemIndexRowAndColumn_RowMajor()
        {
            Slots(9);
            Update(Range(100, 9), out _, columns: 4);
            var cell = _cells.ToDictionary(c => c.Index);
            Assert.That((cell[0].Item, cell[0].Row, cell[0].Column), Is.EqualTo((100, 0, 0)));
            Assert.That((cell[5].Item, cell[5].Row, cell[5].Column), Is.EqualTo((105, 1, 1)));
            Assert.That((cell[8].Item, cell[8].Row, cell[8].Column), Is.EqualTo((108, 2, 0)));
        }

        [Test]
        public void PartialLastRow_TheCellsPastTheItemsStayEmpty()
        {
            // 7 items in 3 columns: row 2 has one cell; the delegates of cells 7 and 8 do not run.
            Slots(9);
            var table = (TableView)Update(Range(0, 7), out _);
            Assert.That(_cells.Where(c => c.Index >= 0).Select(c => c.Index), Is.EqualTo(Enumerable.Range(0, 7)));
            Assert.That(table.SlotRows.AsSpan().ToArray(), Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5, 6, -1, -1 }));
            Assert.That(table.ChildItems, Has.Length.EqualTo(9));
        }

        [Test]
        public void ColumnCount0_RunsNoCell()
        {
            Slots(3);
            Update(Range(0, 10), out _, columns: 0);
            Assert.That(_cells.Where(c => c.Index >= 0), Is.Empty);
        }

        [Test]
        public void CurrentAndSelection_AreCells()
        {
            Slots(9);
            Update(Range(0, 10), out _, current: Channel.Create(4), selection: Channel.Create(new[] { 2, 6 }.ToSpread()));
            Assert.That(_cells.Where(c => c.IsCurrent).Select(c => c.Index), Is.EqualTo(new[] { 4 }));
            Assert.That(_cells.Where(c => c.IsSelected).Select(c => c.Index), Is.EqualTo(new[] { 2, 6 }));
        }

        [Test]
        public void SlotRows_AreSentAfterTheChildren()
        {
            Frame(Range(0, 10));
            Slots(3);
            Assert.That(Frame(Range(0, 10)), Does.Contain("SET 1 SlotRows ints(0,1,2)"));
        }

        [Test]
        public void UserCurrentAndSelection_GoIntoTheChannelsActivatedIsAPulse()
        {
            var current = Channel.Create(-1);
            var selection = Channel.Create(Spread<int>.Empty);
            Update(Range(0, 10), out _, current: current, selection: selection);
            _router.Dispatch(new FeedbackRouterTests.Poll().ValueI32(_handle, 5).Bytes);
            _router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.ViewSelection, _handle, I32(3, 4, 5)).Bytes);
            _router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.ViewActivated, _handle, I32(5)).Bytes);
            Update(Range(0, 10), out int first, current: current, selection: selection);
            Update(Range(0, 10), out int second, current: current, selection: selection);
            Assert.That((current.Value, selection.Value, first, second), Is.EqualTo((5, new[] { 3, 4, 5 }.ToSpread(), 5, -1)));
        }

        [Test]
        public void ChangedItemOutput_WrittenAtItsCell()
        {
            var items = Channel.Create(Range(0, 10));
            Slots(6);
            Update(items.Value, out _, itemsChannel: items);
            Update(items.Value, out _, itemsChannel: items);
            _cells.Single(c => c.Index == 5).Change = _ => 105;
            Update(items.Value, out _, itemsChannel: items);
            Assert.That(items.Value, Is.EqualTo(new[] { 0, 1, 2, 3, 4, 105, 6, 7, 8, 9 }));
        }

        [Test]
        public void InsertAtTheHead_InsertEdit_SameItemsSendNothing()
        {
            Frame(Range(0, 100));
            Assert.That(Frame(Range(-1, 101)), Is.EqualTo(new[] { "MODEL 1 Insert(0,1)" }));
            Assert.That(Frame(Range(-1, 101)), Is.Empty);
        }

        [Test]
        public void Remove_AnyCellOfARow_RemovesTheWholeRowOnce()
        {
            var items = Channel.Create(Range(0, 9));
            Slots(9);
            Update(items.Value, out _, itemsChannel: items);
            _cells.Single(c => c.Index == 3).Remove = true;
            _cells.Single(c => c.Index == 5).Remove = true;
            Update(items.Value, out _, itemsChannel: items);
            Assert.That(_removed, Is.EqualTo(new[] { 3, 4, 5 }));
            Assert.That(items.Value, Is.EqualTo(new[] { 0, 1, 2, 6, 7, 8 }));
        }

        [Test]
        public void Remove_InThePartialLastRow_RemovesWhatItHas()
        {
            var items = Channel.Create(Range(0, 8));
            Slots(8);
            Update(items.Value, out _, itemsChannel: items);
            _cells.Single(c => c.Index == 7).Remove = true;
            Update(items.Value, out _, itemsChannel: items);
            Assert.That(_removed, Is.EqualTo(new[] { 6, 7 }));
            Assert.That(items.Value, Is.EqualTo(Range(0, 6)));
        }

        [Test]
        public void Remove_ShiftsCurrentAndSelectionBehindIt()
        {
            var items = Channel.Create(Range(0, 9));
            var current = Channel.Create(7);
            var selection = Channel.Create(new[] { 1, 4, 8 }.ToSpread());
            Slots(9);
            Update(items.Value, out _, current: current, selection: selection, itemsChannel: items);
            _cells.Single(c => c.Index == 4).Remove = true;
            Update(items.Value, out _, current: current, selection: selection, itemsChannel: items);
            Update(items.Value, out _, current: current, selection: selection, itemsChannel: items);
            Assert.That((current.Value, selection.Value), Is.EqualTo((4, new[] { 1, 5 }.ToSpread())));
        }
    }
}
