using System;
using System.Collections.Generic;
using VL.Qt.Wire;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// The row model edits of an item view from its last items to its new ones (docs/design/item-views.md, Model). The common
    /// head and tail stay; between them a shortest edit script on item equality (Myers), with the edit distance capped at
    /// <see cref="MaxEditDistance"/>. Rows carry no data in Qt, so a changed item at the same place is no edit: a run of
    /// removed and inserted items between two equal ones keeps the rows it replaces and removes or inserts only the difference.
    /// One removed and one inserted run of the same items is a move. Above the cap: a reset, or no edit if the count stayed.
    /// Allocates only on the first diff that reaches the script (its buffers are kept).
    /// </summary>
    internal sealed class ListModelDiff
    {
        /// <summary>Most inserted plus removed items the script looks for; above it the model resets.</summary>
        public const int MaxEditDistance = 64;

        private const int width = 2 * MaxEditDistance + 3;
        private const int offset = MaxEditDistance + 1;

        private readonly record struct Step(bool Insert, int X, int Y);

        private readonly List<Step> _steps = new();
        private int[]? _v;
        private int[]? _trace;

        /// <summary>Writes the edits that lead from <paramref name="old"/> to <paramref name="next"/> into <paramref name="edits"/> (cleared first).</summary>
        public void Diff<T>(ReadOnlySpan<T> old, ReadOnlySpan<T> next, List<ModelEdit> edits)
        {
            edits.Clear();
            var cmp = EqualityComparer<T>.Default;
            int common = Math.Min(old.Length, next.Length);
            int head = 0;
            while (head < common && cmp.Equals(old[head], next[head]))
                head++;
            int tail = 0;
            while (tail < common - head && cmp.Equals(old[old.Length - 1 - tail], next[next.Length - 1 - tail]))
                tail++;
            var a = old.Slice(head, old.Length - head - tail);
            var b = next.Slice(head, next.Length - head - tail);
            if (a.Length == 0 && b.Length == 0)
                return;
            if (a.Length == 0)
            {
                edits.Add(ModelEdit.Insert(head, b.Length));
                return;
            }
            if (b.Length == 0)
            {
                edits.Add(ModelEdit.Remove(head, a.Length));
                return;
            }
            if (!Script(a, b, cmp))
            {
                if (old.Length != next.Length)
                    edits.Add(ModelEdit.Reset(next.Length));
                return;
            }
            Emit(head, edits);
            TryMove(old, next, cmp, edits);
        }

        /// <summary>Myers' forward search with backtracking into <see cref="_steps"/>; false if the distance exceeds the cap.</summary>
        private bool Script<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b, EqualityComparer<T> cmp)
        {
            int n = a.Length, m = b.Length;
            if (Math.Abs(n - m) > MaxEditDistance)
                return false;
            var v = _v ??= new int[width];
            var trace = _trace ??= new int[(MaxEditDistance + 1) * width];
            v[offset + 1] = 0;
            int end = -1;
            for (int d = 0; d <= MaxEditDistance && end < 0; d++)
            {
                for (int k = -d; k <= d; k += 2)
                {
                    int x = k == -d || (k != d && v[offset + k - 1] < v[offset + k + 1]) ? v[offset + k + 1] : v[offset + k - 1] + 1;
                    int y = x - k;
                    while (x < n && y < m && cmp.Equals(a[x], b[y]))
                    {
                        x++;
                        y++;
                    }
                    v[offset + k] = x;
                    if (x >= n && y >= m)
                    {
                        end = d;
                        break;
                    }
                }
                Array.Copy(v, 0, trace, d * width, width);
            }
            if (end < 0)
                return false;
            _steps.Clear();
            int cx = n, cy = m;
            for (int d = end; d > 0; d--)
            {
                int prev = (d - 1) * width + offset;
                int k = cx - cy;
                bool insert = k == -d || (k != d && trace[prev + k - 1] < trace[prev + k + 1]);
                int pk = insert ? k + 1 : k - 1;
                int px = trace[prev + pk];
                _steps.Add(new Step(insert, px, px - pk));
                cx = px;
                cy = px - pk;
            }
            _steps.Reverse();
            return true;
        }

        /// <summary>
        /// One edit per run of steps without equal items between them: the rows it replaces stay, the rest is removed or inserted.
        /// Before a run at new index y, the rows are new[0..y) followed by the old rest, so y is its position.
        /// </summary>
        private void Emit(int head, List<ModelEdit> edits)
        {
            int i = 0;
            while (i < _steps.Count)
            {
                int x = _steps[i].X, y = _steps[i].Y, start = y, removed = 0, inserted = 0;
                while (i < _steps.Count && _steps[i].X == x && _steps[i].Y == y)
                {
                    if (_steps[i].Insert)
                    {
                        inserted++;
                        y++;
                    }
                    else
                    {
                        removed++;
                        x++;
                    }
                    i++;
                }
                if (removed > inserted)
                    edits.Add(ModelEdit.Remove(head + start + inserted, removed - inserted));
                else if (inserted > removed)
                    edits.Add(ModelEdit.Insert(head + start + removed, inserted - removed));
            }
        }

        /// <summary>A remove and an insert of the same items is a move (current row and selection go with it).</summary>
        private static void TryMove<T>(ReadOnlySpan<T> old, ReadOnlySpan<T> next, EqualityComparer<T> cmp, List<ModelEdit> edits)
        {
            if (edits.Count != 2 || edits[0].B != edits[1].B)
                return;
            int count = edits[0].B, from, to;
            if (edits[0].Kind == Protocol.ModelEdit.Remove && edits[1].Kind == Protocol.ModelEdit.Insert)
            {
                // The remove applies to the old rows, the insert is the last edit: its position is the final one.
                from = edits[0].A;
                to = edits[1].A;
            }
            else if (edits[0].Kind == Protocol.ModelEdit.Insert && edits[1].Kind == Protocol.ModelEdit.Remove)
            {
                // The remove applies after the insert: behind it, its rows are old ones shifted by count, in front the insert moves back.
                int insertAt = edits[0].A, removeAt = edits[1].A;
                if (removeAt >= insertAt + count)
                {
                    from = removeAt - count;
                    to = insertAt;
                }
                else if (removeAt + count <= insertAt)
                {
                    from = removeAt;
                    to = insertAt - count;
                }
                else
                    return;
            }
            else
                return;
            if (from == to)
                return;
            for (int i = 0; i < count; i++)
                if (!cmp.Equals(old[from + i], next[to + i]))
                    return;
            edits.Clear();
            edits.Add(ModelEdit.Move(from, to, count));
        }
    }
}
