using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>
    /// A rich text patched as a chain of spans, paragraphs and line breaks, each with its own style, role and link. Immutable:
    /// every node of the chain appends one run to the text it gets.
    /// </summary>
    /// <remarks>
    /// Equality is structural and cheap: kind, text, role and link of every run, and the style by identity (a TextStyle node
    /// returns the same style while its pins do not change). An unchanged chain therefore compares equal without allocating and
    /// sends nothing; two chains that are equal also send the same runs and slots.
    /// <para>
    /// Span styles go to the style table of the element (SET_TEXT_STYLES) from slot <see cref="Protocol.TextStyleFirstSpanSlot"/>
    /// on: one slot per distinct style instance, numbered in the order of first use, so spans fed by one TextStyle node share a
    /// slot, and a style that changes its values keeps its slot. Animating the weight of one span then sends one field of one slot
    /// and no runs. A run without a style (null or empty) has slot 0. Styles beyond the last u16 slot get slot 0.
    /// </para>
    /// </remarks>
    public sealed class RichText : IEquatable<RichText>
    {
        /// <summary>The text with no runs: the start of every chain.</summary>
        internal static readonly RichText Empty = new();

        // A chain is a list of links from the last run to Empty: appending allocates one link, and two chains that share a start
        // compare only up to the shared link.
        private readonly RichText? _previous;
        private readonly RichTextRun _run;
        private readonly int _count;
        // Filled on first use (by the writer), once per chain instance; a race fills them twice with equal content.
        private RichTextRun[]? _runs;
        private ushort[]? _runSlots;
        private TextStyle[]? _slotStyles;

        private RichText()
        {
        }

        private RichText(RichText previous, in RichTextRun run)
        {
            _previous = previous;
            _run = run;
            _count = previous._count + 1;
        }

        /// <summary>Number of runs.</summary>
        internal int Count => _count;

        /// <summary>Returns the chain with <paramref name="run"/> appended.</summary>
        internal RichText Append(in RichTextRun run) => new(this, run);

        /// <summary>Returns the chain with a span appended: text with its style (null = none), role and link (empty = none).</summary>
        internal RichText AddSpan(string? text, TextStyle? style, TextRole role, string? link)
            => Append(new RichTextRun(RichTextRunKind.Span, text ?? string.Empty, style, role, link ?? string.Empty));

        /// <summary>Returns the chain with a paragraph appended: the following runs are a new block with this style and role.</summary>
        internal RichText AddParagraph(TextStyle? style, TextRole role)
            => Append(new RichTextRun(RichTextRunKind.Paragraph, string.Empty, style, role, string.Empty));

        /// <summary>Returns the chain with a line break appended.</summary>
        internal RichText AddLineBreak()
            => Append(new RichTextRun(RichTextRunKind.LineBreak, string.Empty, null, TextRole.None, string.Empty));

        /// <summary>The runs in order.</summary>
        internal ReadOnlySpan<RichTextRun> Runs => _runs ??= Materialize();

        /// <summary>The style slot of every run (index = run): 0 or a slot from <see cref="Protocol.TextStyleFirstSpanSlot"/> on.</summary>
        internal ReadOnlySpan<ushort> RunSlots
        {
            get
            {
                if (_runSlots is null)
                    AssignSlots();
                return _runSlots;
            }
        }

        /// <summary>The style of every slot in use: index i is slot <see cref="Protocol.TextStyleFirstSpanSlot"/> + i.</summary>
        internal ReadOnlySpan<TextStyle> SlotStyles
        {
            get
            {
                if (_slotStyles is null)
                    AssignSlots();
                return _slotStyles;
            }
        }

        private RichTextRun[] Materialize()
        {
            var runs = _count == 0 ? Array.Empty<RichTextRun>() : new RichTextRun[_count];
            var link = this;
            for (var i = _count - 1; i >= 0; i--)
            {
                runs[i] = link._run;
                link = link._previous!;
            }
            return runs;
        }

        [MemberNotNull(nameof(_runSlots), nameof(_slotStyles))]
        private void AssignSlots()
        {
            var runs = Runs;
            var slots = new ushort[runs.Length];
            var styles = new List<TextStyle>();
            // Identity, not value: a style keeps its slot while its values change (remarks). Few styles: a linear search.
            Dictionary<TextStyle, int>? index = null;
            const int maxSlots = ushort.MaxValue - Protocol.TextStyleFirstSpanSlot + 1;
            for (var i = 0; i < runs.Length; i++)
            {
                var style = runs[i].Style;
                if (style is null || style.IsEmpty)
                    continue;
                var at = -1;
                if (index is not null)
                {
                    if (index.TryGetValue(style, out var found))
                        at = found;
                }
                else
                {
                    for (var s = 0; s < styles.Count && at < 0; s++)
                        if (ReferenceEquals(styles[s], style))
                            at = s;
                }
                if (at < 0)
                {
                    if (styles.Count == maxSlots)
                        continue;
                    at = styles.Count;
                    styles.Add(style);
                    if (index is not null)
                        index.Add(style, at);
                    else if (styles.Count > 16)
                    {
                        index = new Dictionary<TextStyle, int>(ReferenceEqualityComparer.Instance);
                        for (var s = 0; s < styles.Count; s++)
                            index.Add(styles[s], s);
                    }
                }
                slots[i] = (ushort)(Protocol.TextStyleFirstSpanSlot + at);
            }
            _slotStyles = styles.ToArray();
            _runSlots = slots;
        }

        /// <summary>Returns true if both chains have the same runs (remarks: styles by identity).</summary>
        public bool Equals(RichText? other)
        {
            if (other is null || other._count != _count)
                return false;
            var a = this;
            var b = other;
            // Both end in Empty after the same number of links, so the walk stops at the first shared link at the latest.
            while (!ReferenceEquals(a, b))
            {
                if (!a._run.Same(b._run))
                    return false;
                a = a._previous!;
                b = b._previous!;
            }
            return true;
        }

        public override bool Equals(object? obj) => obj is RichText other && Equals(other);

        public override int GetHashCode()
            => _count == 0 ? 0 : HashCode.Combine(_count, _run.Kind, _run.Text, _run.Role, _run.Link, _run.Style is null ? 0 : RuntimeHelpers.GetHashCode(_run.Style));

        /// <summary>The plain text: spans as they are, a new line for each paragraph after the first run and for each line break.</summary>
        public override string ToString()
        {
            var sb = new StringBuilder();
            var runs = Runs;
            for (var i = 0; i < runs.Length; i++)
            {
                switch (runs[i].Kind)
                {
                    case RichTextRunKind.Span:
                        sb.Append(runs[i].Text);
                        break;
                    case RichTextRunKind.Paragraph when sb.Length > 0:
                    case RichTextRunKind.LineBreak:
                        sb.Append('\n');
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
