using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using VL.Qt.Nodes;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>ListModelDiff: head and tail, Myers between them with the cap, replaces in place, moves, reset above the cap.</summary>
    public class ListModelDiffTests
    {
        private readonly ListModelDiff _diff = new();
        private readonly List<ModelEdit> _edits = new();

        private string[] Diff<T>(T[] old, T[] next)
        {
            _diff.Diff<T>(old, next, _edits);
            return _edits.Select(e => e.ToString()).ToArray();
        }

        private static int[] Range(int start, int count) => Enumerable.Range(start, count).ToArray();

        [Test]
        public void SameItems_NoEdit() => Assert.That(Diff(Range(0, 10), Range(0, 10)), Is.Empty);

        [Test]
        public void Empty_ToItems_InsertsAll() => Assert.That(Diff(Array.Empty<int>(), Range(0, 5)), Is.EqualTo(new[] { "Insert(0,5)" }));

        [Test]
        public void Items_ToEmpty_RemovesAll() => Assert.That(Diff(Range(0, 5), Array.Empty<int>()), Is.EqualTo(new[] { "Remove(0,5)" }));

        [Test]
        public void Appended_InsertAtTheTail() => Assert.That(Diff(Range(0, 10), Range(0, 13)), Is.EqualTo(new[] { "Insert(10,3)" }));

        [Test]
        public void InsertedAtTheHead() => Assert.That(Diff(Range(0, 10), Range(-1, 11)), Is.EqualTo(new[] { "Insert(0,1)" }));

        [Test]
        public void RemovedInTheMiddle() =>
            Assert.That(Diff(Range(0, 10), new[] { 0, 1, 2, 5, 6, 7, 8, 9 }), Is.EqualTo(new[] { "Remove(3,2)" }));

        [Test]
        public void ManyInsertedAtOnePlace_OneInsertWithoutTheCap() =>
            Assert.That(Diff(Range(0, 10), Range(0, 5).Concat(Range(100, 200)).Concat(Range(5, 5)).ToArray()), Is.EqualTo(new[] { "Insert(5,200)" }));

        [Test]
        public void ChangedItemInPlace_NoEdit() =>
            Assert.That(Diff(new[] { "a", "b", "c", "d" }, new[] { "a", "B", "c", "d" }), Is.Empty);

        [Test]
        public void ChangedRunLongerThanBefore_InsertsOnlyTheDifference() =>
            Assert.That(Diff(new[] { "a", "b", "c", "d" }, new[] { "a", "X", "Y", "Z", "d" }), Is.EqualTo(new[] { "Insert(3,1)" }));

        [Test]
        public void InsertAndRemoveApart_TwoEditsInOrder() =>
            // The remove counts on the rows the insert left: item 7 is at 8 then.
            Assert.That(Diff(Range(0, 10), new[] { 0, 1, 99, 2, 3, 4, 5, 6, 8, 9 }), Is.EqualTo(new[] { "Insert(2,1)", "Remove(8,1)" }));

        [Test]
        public void ItemMovedDown_Move() =>
            Assert.That(Diff(new[] { "A", "B", "C", "D", "E" }, new[] { "A", "C", "D", "B", "E" }), Is.EqualTo(new[] { "Move(1,3,1)" }));

        [Test]
        public void ItemMovedUp_Move() =>
            Assert.That(Diff(new[] { "A", "B", "C", "D", "E" }, new[] { "A", "D", "B", "C", "E" }), Is.EqualTo(new[] { "Move(3,1,1)" }));

        [Test]
        public void TwoItemsMoved_Move() =>
            Assert.That(Diff(Range(0, 10), new[] { 0, 3, 4, 5, 6, 1, 2, 7, 8, 9 }), Is.EqualTo(new[] { "Move(1,5,2)" }));

        [Test]
        public void BeyondTheCap_OtherCount_Reset() =>
            Assert.That(Diff(Range(0, 200), Range(1000, 101)), Is.EqualTo(new[] { "Reset(101)" }));

        [Test]
        public void BeyondTheCap_SameCount_NoEdit() => Assert.That(Diff(Range(0, 100), Range(100, 100)), Is.Empty);

        [TestCase(ListModelDiff.MaxEditDistance)]
        [TestCase(ListModelDiff.MaxEditDistance + 1)]
        public void SingleRemovesApart_ScriptUpToTheCap(int removes)
        {
            // Every sixth item goes: one remove per item, the distance is the number of removes.
            var old = Range(0, 600);
            var next = old.Where(i => !(i % 6 == 3 && i / 6 < removes)).ToArray();
            var edits = Diff(old, next);
            if (removes <= ListModelDiff.MaxEditDistance)
                Assert.That(edits, Has.Length.EqualTo(removes).And.All.StartsWith("Remove("));
            else
                Assert.That(edits, Is.EqualTo(new[] { $"Reset({next.Length})" }));
        }

        [Test]
        public void NullItems_Compare()
            => Assert.That(Diff(new string?[] { "a", null, "c" }, new string?[] { "a", null, "x", "c" }), Is.EqualTo(new[] { "Insert(2,1)" }));

        /// <summary>Random edits on unique items: every script applies to the rows (bounds), ends at the new count, and keeps the
        /// rows of items that stay where they are, so Qt keeps their delegates.</summary>
        [Test]
        public void Random_EditsApplyAndKeepTheRows([Range(0, 199)] int seed)
        {
            var rnd = new Random(seed);
            var old = Range(0, rnd.Next(0, 60));
            var next = old.ToList();
            int fresh = 1000;
            for (int n = rnd.Next(0, 12); n > 0; n--)
            {
                int op = rnd.Next(3);
                if (op == 0 || next.Count == 0)
                    next.Insert(rnd.Next(next.Count + 1), fresh++);
                else if (op == 1)
                    next.RemoveAt(rnd.Next(next.Count));
                else
                    next[rnd.Next(next.Count)] = fresh++;
            }
            _diff.Diff<int>(old, next.ToArray(), _edits);

            // Rows as the items they were built for; inserted rows are new (-1).
            var rows = old.ToList();
            foreach (var e in _edits)
            {
                switch (e.Kind)
                {
                    case Protocol.ModelEdit.Reset:
                        Assert.Fail($"reset for {old.Length} -> {next.Count} items");
                        break;
                    case Protocol.ModelEdit.Insert:
                        Assert.That(e.A >= 0 && e.A <= rows.Count && e.B > 0, $"{e} on {rows.Count} rows");
                        rows.InsertRange(e.A, Enumerable.Repeat(-1, e.B));
                        break;
                    case Protocol.ModelEdit.Remove:
                        Assert.That(e.A >= 0 && e.B > 0 && e.A + e.B <= rows.Count, $"{e} on {rows.Count} rows");
                        rows.RemoveRange(e.A, e.B);
                        break;
                    case Protocol.ModelEdit.Move:
                        Assert.That(e.A >= 0 && e.B >= 0 && e.C > 0 && e.A + e.C <= rows.Count && e.B + e.C <= rows.Count && e.A != e.B, $"{e} on {rows.Count} rows");
                        var moved = rows.GetRange(e.A, e.C);
                        rows.RemoveRange(e.A, e.C);
                        rows.InsertRange(e.B, moved);
                        break;
                }
            }
            Assert.That(rows, Has.Count.EqualTo(next.Count));
            // Every kept row that holds an item of the new items holds it at its new index.
            for (int i = 0; i < rows.Count; i++)
                if (rows[i] >= 0 && next.Contains(rows[i]))
                    Assert.That(rows[i], Is.EqualTo(next[i]), $"row {i}: {string.Join(",", rows)} vs {string.Join(",", next)}");
        }
    }
}
