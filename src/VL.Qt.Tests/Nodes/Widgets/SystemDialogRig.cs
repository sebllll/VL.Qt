using System;
using System.Buffers.Binary;
using System.Linq;
using System.Text;
using VL.Qt.Elements;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>
    /// Test bench of a system dialog node: the reconciler (change detection, commands as text), the feedback router with the handle
    /// of the node's slot and the events QtNative sends when the user closes the dialog.
    /// </summary>
    internal sealed class SystemDialogRig
    {
        private readonly FeedbackRouter _router = new();
        private readonly RecordingSink _sink = new();
        private readonly Reconciler _reconciler;
        private readonly uint _handle;

        /// <summary>Handle of the node's slot in the router: the one QtNative's events carry.</summary>
        public uint Handle => _handle;

        public SystemDialogRig(ElementFeedback feedback)
        {
            _handle = _router.Acquire(new FeedbackSlot(feedback, 0));
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        /// <summary>Reconciles <paramref name="element"/> as the only element of the scene and returns the commands it sent.</summary>
        public string[] Frame(IElement element)
        {
            _sink.Clear();
            _reconciler.Update((Element)element, SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        public DispatchResult Dispatch(FeedbackRouterTests.Poll poll) => _router.Dispatch(poll.Bytes);

        public static string SetValue(bool v) => $"SET 1 Value bool({(v ? 1 : 0)})";

        // --- What QtNative sends, in its order: selection (accepted only), the record, the value event of the close. ---

        /// <summary>The user accepted the dialog; <paramref name="selection"/> is the selection event (null: none, like MessageDialog).</summary>
        public DispatchResult Accept(DialogButton button = DialogButton.None, byte[]? selection = null, ushort selectionType = 0)
            => Dispatch(Close(button, DialogResult.Accepted, selection, selectionType));

        /// <summary>The user cancelled the dialog (no selection event).</summary>
        public DispatchResult Cancel(DialogButton button = DialogButton.None)
            => Dispatch(Close(button, DialogResult.Rejected, null, 0));

        public FeedbackRouterTests.Poll Close(DialogButton button, DialogResult result, byte[]? selection, ushort selectionType)
        {
            var poll = new FeedbackRouterTests.Poll();
            if (selection != null)
                Selection(poll, selectionType, selection);
            poll.Add(Protocol.EventId.Dialog, _handle, Record(button, result));
            return poll.Value(_handle, Protocol.ValueType.Bool, new byte[] { 0 });
        }

        /// <summary>EVENT_DIALOG_SELECTION: u16 value type, u16 0, the value as in SET.</summary>
        public FeedbackRouterTests.Poll Selection(FeedbackRouterTests.Poll poll, ushort type, byte[] value)
        {
            var p = new byte[4 + value.Length];
            BinaryPrimitives.WriteUInt16LittleEndian(p, type);
            value.CopyTo(p, 4);
            return poll.Add(Protocol.EventId.DialogSelection, _handle, p);
        }

        public static byte[] Record(DialogButton button, DialogResult result)
        {
            var p = new byte[8];
            BinaryPrimitives.WriteUInt32LittleEndian(p, (uint)button);
            BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(4), (uint)result);
            return p;
        }

        // --- Values as in SET (and in EVENT_VALUE). ---

        /// <summary>LIST of STRING: u16 element type, u16 0, u32 count, each u32 length + UTF-8 padded to 4.</summary>
        public static byte[] StringList(params string[] values)
        {
            var b = new System.Collections.Generic.List<byte>();
            b.AddRange(BitConverter.GetBytes((ushort)Protocol.ValueType.String));
            b.AddRange(new byte[2]);
            b.AddRange(BitConverter.GetBytes((uint)values.Length));
            foreach (var v in values)
            {
                var utf8 = Encoding.UTF8.GetBytes(v);
                b.AddRange(BitConverter.GetBytes((uint)utf8.Length));
                b.AddRange(utf8);
                while (b.Count % 4 != 0)
                    b.Add(0);
            }
            return b.ToArray();
        }

        public static byte[] ColorValue(float r, float g, float b, float a)
            => new[] { r, g, b, a }.SelectMany(BitConverter.GetBytes).ToArray();

        /// <summary>FONT: f32 pixel size, i32 weight, u8 italic, 3 x 0, u32 family length, family.</summary>
        public static byte[] FontValue(float pixelSize, int weight, bool italic, string family)
        {
            var utf8 = Encoding.UTF8.GetBytes(family);
            var p = new byte[Protocol.FontValueHeaderSize + utf8.Length];
            BinaryPrimitives.WriteSingleLittleEndian(p, pixelSize);
            BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(4), weight);
            p[8] = (byte)(italic ? 1 : 0);
            BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(12), (uint)utf8.Length);
            utf8.CopyTo(p, Protocol.FontValueHeaderSize);
            return p;
        }
    }
}
