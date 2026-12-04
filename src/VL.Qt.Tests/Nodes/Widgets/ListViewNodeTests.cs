using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Support;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>ListView node: the row model as SET_MODEL (reset on create, edits after), no work for the same items, Row Height.</summary>
    public class ListViewNodeTests
    {
        private sealed class Row : IListViewDelegate<int>
        {
            public IElement? Update(int item, int index) => null;
        }

        private ListViewNode<int> _node = null!;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new ListViewNode<int>(new RecordingMessages().Errors, () => new Row());
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private IElement Update(Spread<int> items, float rowHeight = 0.4f)
            => _node.Update(items, new Vector2(4, 3), Matrix.Identity, RectangleAnchor.TopLeft, rowHeight, 1, false, null, null,
                out _, out _, out _);

        private string[] Frame(Spread<int> items, float rowHeight = 0.4f)
        {
            _sink.Clear();
            _reconciler.Update((Element)Update(items, rowHeight), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private static Spread<int> Range(int start, int count) => Enumerable.Range(start, count).ToSpread();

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
    }
}
