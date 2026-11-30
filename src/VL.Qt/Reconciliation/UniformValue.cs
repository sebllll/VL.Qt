using System;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Qt.Elements;
using VL.Qt.Wire;

namespace VL.Qt.Reconciliation
{
    /// <summary>
    /// One uniform as QtNative holds it: wire value type, the value and, for samplers, the resolved id (element
    /// child id for a texture, image resource id for an image). Value equality decides what is sent again.
    /// An array (<see cref="Protocol.ValueType.List"/>) keeps the patch's spread in <see cref="Items"/> (not copied; a spread is
    /// immutable) and is equal to another when its elements are, compared exactly like the scalars.
    /// </summary>
    internal readonly record struct UniformValue(ushort ValueType, Matrix Numbers, int Integer, ulong Handle, ISpread? Items = null)
    {
        public bool Equals(UniformValue other)
            => ValueType == other.ValueType && Numbers == other.Numbers && Integer == other.Integer && Handle == other.Handle && ItemsEqual(Items, other.Items);

        public override int GetHashCode() => HashCode.Combine(ValueType, Numbers, Integer, Handle, Items?.Count ?? 0);

        private static bool ItemsEqual(ISpread? x, ISpread? y)
        {
            if (ReferenceEquals(x, y))
                return true;
            return x switch
            {
                Spread<float> a => y is Spread<float> b && ExactComparer.FloatsEqual<float>(a.AsSpan(), b.AsSpan()),
                Spread<int> a => y is Spread<int> b && a.AsSpan().SequenceEqual(b.AsSpan()),
                Spread<bool> a => y is Spread<bool> b && a.AsSpan().SequenceEqual(b.AsSpan()),
                Spread<Vector2> a => y is Spread<Vector2> b && ExactComparer.FloatsEqual<Vector2>(a.AsSpan(), b.AsSpan()),
                Spread<Vector3> a => y is Spread<Vector3> b && ExactComparer.FloatsEqual<Vector3>(a.AsSpan(), b.AsSpan()),
                Spread<Vector4> a => y is Spread<Vector4> b && ExactComparer.FloatsEqual<Vector4>(a.AsSpan(), b.AsSpan()),
                Spread<Color4> a => y is Spread<Color4> b && ExactComparer.FloatsEqual<Color4>(a.AsSpan(), b.AsSpan()),
                Spread<Matrix> a => y is Spread<Matrix> b && ExactComparer.FloatsEqual<Matrix>(a.AsSpan(), b.AsSpan()),
                _ => false,
            };
        }
    }
}
