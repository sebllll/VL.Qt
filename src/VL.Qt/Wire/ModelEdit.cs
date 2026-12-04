namespace VL.Qt.Wire
{
    /// <summary>
    /// One edit of SET_MODEL (<see cref="Protocol.ModelEdit"/>): the row model of an item view changes by it, on the rows the edits
    /// before it left. Made by <see cref="Nodes.ListModelDiff"/>, written by <see cref="ICommandSink.SetModel"/>.
    /// </summary>
    internal readonly record struct ModelEdit(uint Kind, int A, int B, int C)
    {
        /// <summary>The model gets <paramref name="count"/> rows; Qt drops every delegate and the scroll position.</summary>
        public static ModelEdit Reset(int count) => new(Protocol.ModelEdit.Reset, count, 0, 0);

        /// <summary><paramref name="count"/> rows come in at <paramref name="at"/>.</summary>
        public static ModelEdit Insert(int at, int count) => new(Protocol.ModelEdit.Insert, at, count, 0);

        /// <summary>The <paramref name="count"/> rows at <paramref name="at"/> go.</summary>
        public static ModelEdit Remove(int at, int count) => new(Protocol.ModelEdit.Remove, at, count, 0);

        /// <summary>The <paramref name="count"/> rows at <paramref name="from"/> move so that the first is at <paramref name="to"/> afterwards.</summary>
        public static ModelEdit Move(int from, int to, int count) => new(Protocol.ModelEdit.Move, from, to, count);

        public override string ToString() => Kind switch
        {
            Protocol.ModelEdit.Reset => $"Reset({A})",
            Protocol.ModelEdit.Insert => $"Insert({A},{B})",
            Protocol.ModelEdit.Remove => $"Remove({A},{B})",
            Protocol.ModelEdit.Move => $"Move({A},{B},{C})",
            _ => $"Edit{Kind}({A},{B},{C})",
        };
    }
}
