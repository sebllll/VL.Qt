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
    /// <summary>The header views: the link key, the sections and the titles come from the table they are connected to.</summary>
    public class HeaderViewNodeTests
    {
        private RecordingMessages _messages = null!;
        private TableViewNode<int> _table = null!;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _messages = new RecordingMessages();
            _table = new TableViewNode<int>(new RecordingMessages().Errors, () => new NoCell());
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _table.Dispose();

        private sealed class NoCell : ITableViewDelegate<int>
        {
            public IElement? Update(int item, int index, int row, int column, bool isCurrent, bool isSelected, out int changedItem, out bool remove)
            {
                remove = false;
                changedItem = item;
                return null;
            }
        }

        private IElement Table(int cells = 80, int columns = 4)
            => _table.Update(Enumerable.Range(0, cells).ToSpread(), new Vector2(4, 3), Matrix.Identity, RectangleAnchor.TopLeft, columns, Spread<float>.Empty, 0.4f,
                null, SelectionMode.Single, SelectionBehavior.Cell, null, null, 1, false, null, null, out _, out _, out _, out _, out _);

        [Test]
        public void Horizontal_TakesTheLinkAndTheColumnCountOfTheTable()
        {
            using var header = new HorizontalHeaderViewNode(_messages.Errors);
            var table = (TableView)Table();
            var e = (HorizontalHeaderView)header.Update(table, new Vector2(4, 0.4f), Matrix.Identity, RectangleAnchor.TopLeft, new[] { "A", "B" }.ToSpread(),
                1, false, null, null, out _, out _);
            Assert.That((e.LinkKey, e.Count, e.Titles), Is.EqualTo((table.LinkKey, 4, new[] { "A", "B" }.ToSpread())));
            _sink.Clear();
            _reconciler.Update(e, SpaceMapping.Default);
            Assert.That(_sink.Commands, Does.Contain($"SET 1 ViewLink i32({table.LinkKey})").And.Contain("SET 1 ColumnCount i32(4)").And.Contain("SET 1 HeaderTitles strings(A,B)"));
        }

        [Test]
        public void Vertical_TakesTheRowsTheCellsOfTheTableFill()
        {
            using var header = new VerticalHeaderViewNode(_messages.Errors);
            // 78 cells in 4 columns: 20 rows, the last one partly empty.
            var e = (VerticalHeaderView)header.Update(Table(78, 4), new Vector2(0.6f, 3), Matrix.Identity, RectangleAnchor.TopLeft, Spread<string>.Empty, 1, false, null, null,
                out _, out _);
            Assert.That((e.Count, e.Titles.Count), Is.EqualTo((20, 0)));
        }

        [Test]
        public void ARowCountChangeOfTheTable_ChangesTheHeader()
        {
            using var header = new VerticalHeaderViewNode(_messages.Errors);
            var a = header.Update(Table(80), new Vector2(0.6f, 3), Matrix.Identity, RectangleAnchor.TopLeft, Spread<string>.Empty, 1, false, null, null, out _, out _);
            var b = header.Update(Table(81), new Vector2(0.6f, 3), Matrix.Identity, RectangleAnchor.TopLeft, Spread<string>.Empty, 1, false, null, null, out _, out _);
            Assert.That(((VerticalHeaderView)b).Count, Is.EqualTo(21));
            Assert.That(ReferenceEquals(a, b), Is.False);
        }

        [Test]
        public void NotATable_NoLinkAndAWarning_TheTableClearsIt()
        {
            using var header = new HorizontalHeaderViewNode(_messages.Errors);
            var none = (HorizontalHeaderView)header.Update(null, new Vector2(4, 0.4f), Matrix.Identity, RectangleAnchor.TopLeft, Spread<string>.Empty, 1, false, null, null, out _, out _);
            Assert.That(none.LinkKey, Is.EqualTo(0));
            Assert.That(_messages.Shown, Is.Not.Null);
            header.Update(Table(), new Vector2(4, 0.4f), Matrix.Identity, RectangleAnchor.TopLeft, Spread<string>.Empty, 1, false, null, null, out _, out _);
            Assert.That(_messages.Shown, Is.Null);
        }
    }
}
