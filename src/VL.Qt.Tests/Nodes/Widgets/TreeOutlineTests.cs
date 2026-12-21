using System;
using NUnit.Framework;
using VL.Lib.Collections;
using VL.Qt.Nodes;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>
    /// The outline of a TreeView: depth normalization, the depths of the rows that item edits bring, a reset when a kept row changed its
    /// depth, and no allocation for an unchanged depth spread.
    /// </summary>
    public class TreeOutlineTests
    {
        private static Spread<int> S(params int[] values) => values.ToSpread();

        [Test]
        public void Depths_AreNormalized()
        {
            var outline = new TreeOutline();
            outline.SetDepths(S(2, 1, 5, -1), 5);
            Assert.That(outline.Depths, Is.EqualTo(new[] { 0, 1, 2, 0, 0 }));
            Assert.That((outline.HasChildren(0), outline.HasChildren(1), outline.HasChildren(2), outline.HasChildren(4)),
                Is.EqualTo((true, true, false, false)));
        }

        [Test]
        public void Insert_BringsTheDepthsOfItsRows()
        {
            var outline = new TreeOutline();
            outline.SetDepths(S(0, 1, 0), 3);
            outline.UpdateModel(ReadOnlySpan<ModelEdit>.Empty);
            outline.SetDepths(S(0, 0, 1, 1, 0), 5);
            outline.UpdateModel(new[] { ModelEdit.Insert(0, 1), ModelEdit.Insert(3, 1) });
            Assert.That(outline.Edits, Is.EqualTo(new[] { ModelEdit.Insert(0, 1), ModelEdit.Insert(3, 1) }));
            Assert.That(outline.EditDepths, Is.EqualTo(new[] { 0, 1 }));
        }

        [Test]
        public void Move_KeepsTheDepths_RemoveBringsNone()
        {
            var outline = new TreeOutline();
            outline.SetDepths(S(0, 1, 0, 0), 4);
            outline.UpdateModel(ReadOnlySpan<ModelEdit>.Empty);
            int version = outline.Version;
            outline.SetDepths(S(0, 0, 1), 3);
            outline.UpdateModel(new[] { ModelEdit.Remove(2, 1), ModelEdit.Move(2, 0, 1) });
            Assert.That((outline.Version, outline.Edits.Length, outline.EditDepths.Length), Is.EqualTo((version + 1, 2, 0)));
        }

        [Test]
        public void KeptRowWithAnotherDepth_ResetsWithAllDepths()
        {
            var outline = new TreeOutline();
            outline.SetDepths(S(0, 0), 2);
            outline.UpdateModel(ReadOnlySpan<ModelEdit>.Empty);
            outline.SetDepths(S(0, 0, 1), 3);
            outline.UpdateModel(new[] { ModelEdit.Insert(0, 1) });
            Assert.That(outline.Edits, Is.EqualTo(new[] { ModelEdit.Reset(3) }));
            Assert.That(outline.EditDepths, Is.EqualTo(new[] { 0, 0, 1 }));
        }

        [Test]
        public void SameDepths_NoModelChange_NoAllocation()
        {
            var outline = new TreeOutline();
            outline.SetDepths(S(0, 1, 1, 0), 4);
            outline.UpdateModel(ReadOnlySpan<ModelEdit>.Empty);
            int version = outline.Version;
            var again = S(0, 1, 1, 0);
            var other = S(0, 1, 1, 0);
            outline.SetDepths(again, 4);
            outline.UpdateModel(ReadOnlySpan<ModelEdit>.Empty);
            long before = GC.GetAllocatedBytesForCurrentThread();
            outline.SetDepths(other, 4);
            outline.UpdateModel(ReadOnlySpan<ModelEdit>.Empty);
            outline.SetDepths(again, 4);
            outline.UpdateModel(ReadOnlySpan<ModelEdit>.Empty);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That((outline.Version, allocated), Is.EqualTo((version, 0L)));
        }
    }
}
