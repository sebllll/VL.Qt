using System;
using System.Buffers.Binary;
using System.Text;
using VL.Qt.Wire;

/// <summary>One polled event: id, handle and payload after the handle. The accessors read EVENT_VALUE (u16 type tag, u16 0, value).</summary>
internal readonly record struct WidgetRec(ushort Event, uint Handle, byte[] Payload)
{
    public float F(int i) => BinaryPrimitives.ReadSingleLittleEndian(Payload.AsSpan(4 * i));
    public ushort ValueType => BinaryPrimitives.ReadUInt16LittleEndian(Payload);
    public float F32 => BinaryPrimitives.ReadSingleLittleEndian(Payload.AsSpan(4));
    public int I32 => BinaryPrimitives.ReadInt32LittleEndian(Payload.AsSpan(4));
    public bool Bool => Payload[4] != 0;
    public uint U32 => BinaryPrimitives.ReadUInt32LittleEndian(Payload);
    public float First => F(1);
    public float Second => F(2);

    public string Str
    {
        get
        {
            int n = (int)BinaryPrimitives.ReadUInt32LittleEndian(Payload.AsSpan(4));
            return Encoding.UTF8.GetString(Payload, 8, n);
        }
    }

    /// <summary>One line for a check message: EVENT_VALUE decoded by its type tag, other events as raw bytes.</summary>
    public string Describe()
    {
        if (Event != Protocol.EventId.Value || Payload.Length < 8)
            return $"ev{Event} h{Handle} [{string.Join(",", Payload)}]";
        var text = ValueType switch
        {
            Protocol.ValueType.F32 => F32.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
            Protocol.ValueType.I32 => I32.ToString(),
            Protocol.ValueType.Vec2 => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"({First:0.###}, {Second:0.###})"),
            Protocol.ValueType.String => "\"" + Str.Replace("\n", "\\n") + "\"",
            _ => string.Join(",", Payload),
        };
        return $"h{Handle} value {text}";
    }
}
