using System.Collections.Generic;
using VL.Lib.Reactive;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// State of the Dialog nodes: the open state (<see cref="ValueChannel{T}"/>), the last result and button from the Dialog records
    /// (EVENT_DIALOG) and the optional event channels Result and Clicked Button. Main thread only; allocates nothing per frame once
    /// the record list has its size.
    /// </summary>
    internal sealed class DialogState
    {
        private readonly ValueChannel<bool> _open = new(false);
        private readonly List<DialogRecord> _records = new();

        /// <summary>How the dialog was closed last; None again when it opens.</summary>
        public DialogResult Result { get; private set; }

        /// <summary>Button clicked last; None after Escape or a click outside, and again when the dialog opens.</summary>
        public DialogButton ClickedButton { get; private set; }

        /// <summary>True for one Update after a click or a close by the user.</summary>
        public bool HasChanged { get; private set; }

        /// <summary>
        /// Takes the records and the user's open state from <paramref name="feedback"/>, writes the event channels and returns the
        /// open state. Call once per Update.
        /// </summary>
        public bool Update(IChannel<bool>? open, IChannel<DialogResult>? onResult, IChannel<DialogButton>? onClickedButton, ElementFeedback feedback)
        {
            _records.Clear();
            feedback.TakeDialogRecords(_records);
            bool wasOpen = _open.Value;
            bool value = _open.Update(open, feedback);

            bool valid = onClickedButton.IsValid();
            bool resultValid = onResult.IsValid();
            foreach (var record in _records)
            {
                // Every record is an event, also the same button twice.
                ClickedButton = record.Button;
                if (valid)
                    onClickedButton!.SetValueAndAuthor(record.Button, ChannelAuthors.QtChannelAuthor);
                if (record.Result == DialogResult.None)
                    continue;
                Result = record.Result;
                if (resultValid)
                    onResult!.SetValueAndAuthor(record.Result, ChannelAuthors.QtChannelAuthor);
            }

            // Opened (by the patch): the result of the last time is gone.
            if (value && !wasOpen)
            {
                Result = DialogResult.None;
                ClickedButton = DialogButton.None;
                if (resultValid)
                    onResult!.EnsureValue(DialogResult.None, author: ChannelAuthors.QtChannelAuthor);
            }

            HasChanged = _records.Count > 0 || _open.Bang;
            return value;
        }
    }
}
