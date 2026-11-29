using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Qt.Images;
using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>
    /// One named shader input of a Shader: a member of the shader's uniform block or a sampler2D. Created by the
    /// nodes of category Qt.Elements.Shaders.Uniform (Float, Int, Bool, Vector2/3/4, Color, Matrix, Texture, Image).
    /// The name must match the shader (case sensitive); a wrong name or type shows as warning at the Shader.
    /// </summary>
    public sealed record Uniform
    {
        private Uniform(string name, ushort valueType)
        {
            Name = name ?? string.Empty;
            ValueType = valueType;
        }

        /// <summary>Name of the uniform block member or sampler in the shader.</summary>
        public string Name { get; }

        /// <summary>
        /// Wire value type of SET_UNIFORMS (<see cref="Protocol.ValueType"/>): F32, I32, Bool, Vec2/3/4, Color, Mat4, Ref (element
        /// texture), U64 (image), List (array, <see cref="ElementType"/> and <see cref="Items"/>).
        /// </summary>
        internal ushort ValueType { get; }

        /// <summary>List: wire type of the elements (F32, I32, Bool, Vec2/3/4, Color or Mat4), 0 otherwise.</summary>
        internal ushort ElementType { get; private init; }

        /// <summary>List: the spread of the elements (Spread of float, int, bool, Vector2/3/4, Color4 or Matrix), null otherwise.</summary>
        internal ISpread? Items { get; private init; }

        /// <summary>Float, vector, color and matrix components (Float: M11; Vector2/3/4 and Color: M11..M14; Matrix: all).</summary>
        internal Matrix Numbers { get; private init; }

        /// <summary>Int and Bool (0/1).</summary>
        internal int Integer { get; private init; }

        /// <summary>Texture: the element rendered as texture (becomes a hidden child of the Shader).</summary>
        internal Element? Texture { get; private init; }

        /// <summary>Image: the image resource sampled as texture.</summary>
        internal QtImage? Image { get; private init; }

        internal static Uniform Float(string name, float value) => new(name, Protocol.ValueType.F32) { Numbers = new Matrix { M11 = value } };

        internal static Uniform Int(string name, int value) => new(name, Protocol.ValueType.I32) { Integer = value };

        internal static Uniform Bool(string name, bool value) => new(name, Protocol.ValueType.Bool) { Integer = value ? 1 : 0 };

        internal static Uniform Vector2(string name, Vector2 v) => new(name, Protocol.ValueType.Vec2) { Numbers = new Matrix { M11 = v.X, M12 = v.Y } };

        internal static Uniform Vector3(string name, Vector3 v) => new(name, Protocol.ValueType.Vec3) { Numbers = new Matrix { M11 = v.X, M12 = v.Y, M13 = v.Z } };

        internal static Uniform Vector4(string name, Vector4 v) => new(name, Protocol.ValueType.Vec4) { Numbers = new Matrix { M11 = v.X, M12 = v.Y, M13 = v.Z, M14 = v.W } };

        /// <summary>Straight alpha on the wire; QtNative premultiplies (like Qt's ShaderEffect).</summary>
        internal static Uniform Color(string name, Color4 c) => new(name, Protocol.ValueType.Color) { Numbers = new Matrix { M11 = c.R, M12 = c.G, M13 = c.B, M14 = c.A } };

        /// <summary>Stride matrix, row-major on the wire like SET Transform; QtNative transposes for GLSL.</summary>
        internal static Uniform Matrix(string name, Matrix m) => new(name, Protocol.ValueType.Mat4) { Numbers = m };

        // Arrays: one LIST entry with all elements; null counts as the empty spread.
        internal static Uniform Array(string name, Spread<float>? items) => List(name, Protocol.ValueType.F32, items ?? Spread<float>.Empty);

        internal static Uniform Array(string name, Spread<int>? items) => List(name, Protocol.ValueType.I32, items ?? Spread<int>.Empty);

        internal static Uniform Array(string name, Spread<bool>? items) => List(name, Protocol.ValueType.Bool, items ?? Spread<bool>.Empty);

        internal static Uniform Array(string name, Spread<Vector2>? items) => List(name, Protocol.ValueType.Vec2, items ?? Spread<Vector2>.Empty);

        internal static Uniform Array(string name, Spread<Vector3>? items) => List(name, Protocol.ValueType.Vec3, items ?? Spread<Vector3>.Empty);

        internal static Uniform Array(string name, Spread<Vector4>? items) => List(name, Protocol.ValueType.Vec4, items ?? Spread<Vector4>.Empty);

        /// <summary>Straight alpha on the wire, like <see cref="Color"/>.</summary>
        internal static Uniform Array(string name, Spread<Color4>? items) => List(name, Protocol.ValueType.Color, items ?? Spread<Color4>.Empty);

        /// <summary>Row-major on the wire, like <see cref="Matrix"/>.</summary>
        internal static Uniform Array(string name, Spread<Matrix>? items) => List(name, Protocol.ValueType.Mat4, items ?? Spread<Matrix>.Empty);

        private static Uniform List(string name, ushort elementType, ISpread items) => new(name, Protocol.ValueType.List) { ElementType = elementType, Items = items };

        /// <summary>Texture and Image: how the sampler reads it (null = as its source made it).</summary>
        internal Sampler? Sampler { get; private init; }

        /// <summary>Sampler-only entry for the sampler2D <paramref name="name"/> (pins of shader nodes; null = nothing is sent).</summary>
        internal static Uniform FromSampler(string name, Sampler? sampler) => new(name, Protocol.ValueType.Sampler) { Sampler = sampler };

        internal static Uniform FromTexture(string name, Element? texture, Sampler? sampler = null) => new(name, Protocol.ValueType.Ref) { Texture = texture, Sampler = sampler };

        internal static Uniform FromImage(string name, QtImage? image, Sampler? sampler = null) => new(name, Protocol.ValueType.U64) { Image = image, Sampler = sampler };

        public override string ToString() => $"Uniform {Name}";
    }
}
