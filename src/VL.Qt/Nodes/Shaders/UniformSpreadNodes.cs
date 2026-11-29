using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Collections;
using VL.Model;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// The Spread variants of the uniform nodes, for a shader member that is an array (<c>float w[8];</c>).
    /// </summary>
    [SkipCategory]
    [Category(Categories.Shaders + ".Uniform.Spread")]
    public static class UniformSpreadNodes
    {
        /// <summary>float array uniform (<c>float w[8]</c>).</summary>
        /// <param name="name">Name of the array member in the shader's uniform block.</param>
        /// <param name="values">One value per element. Elements past the length of the array in the shader are ignored, missing ones
        /// are 0.</param>
        [Smell(SymbolSmell.Advanced)]
        public static Uniform Float(string name, Spread<float>? values) => Uniform.Array(name, values);

        /// <summary>int array uniform.</summary>
        /// <param name="name">Name of the array member in the shader's uniform block.</param>
        /// <param name="values">One value per element. Elements past the length of the array in the shader are ignored, missing ones
        /// are 0.</param>
        [Smell(SymbolSmell.Advanced)]
        public static Uniform Int(string name, Spread<int>? values) => Uniform.Array(name, values);

        /// <summary>bool array uniform.</summary>
        /// <param name="name">Name of the array member in the shader's uniform block.</param>
        /// <param name="values">One value per element. Elements past the length of the array in the shader are ignored, missing ones
        /// are 0.</param>
        [Smell(SymbolSmell.Advanced)]
        public static Uniform Bool(string name, Spread<bool>? values) => Uniform.Array(name, values);

        /// <summary>vec2 array uniform.</summary>
        /// <param name="name">Name of the array member in the shader's uniform block.</param>
        /// <param name="values">One value per element. Elements past the length of the array in the shader are ignored, missing ones
        /// are 0.</param>
        [Smell(SymbolSmell.Advanced)]
        public static Uniform Vector2(string name, Spread<Vector2>? values) => Uniform.Array(name, values);

        /// <summary>vec3 array uniform (std140 padding is handled by QtNative).</summary>
        /// <param name="name">Name of the array member in the shader's uniform block.</param>
        /// <param name="values">One value per element. Elements past the length of the array in the shader are ignored, missing ones
        /// are 0.</param>
        [Smell(SymbolSmell.Advanced)]
        public static Uniform Vector3(string name, Spread<Vector3>? values) => Uniform.Array(name, values);

        /// <summary>vec4 array uniform, passed unchanged (use Color for colors).</summary>
        /// <param name="name">Name of the array member in the shader's uniform block.</param>
        /// <param name="values">One value per element. Elements past the length of the array in the shader are ignored, missing ones
        /// are 0.</param>
        [Smell(SymbolSmell.Advanced)]
        public static Uniform Vector4(string name, Spread<Vector4>? values) => Uniform.Array(name, values);

        /// <summary>vec4 array uniform from colors, each premultiplied by alpha like in Qt's ShaderEffect.</summary>
        /// <param name="name">Name of the array member in the shader's uniform block.</param>
        /// <param name="values">One value per element. Elements past the length of the array in the shader are ignored, missing ones
        /// are 0.</param>
        [Smell(SymbolSmell.Advanced)]
        public static Uniform Color(string name, Spread<Color4>? values) => Uniform.Array(name, values);

        /// <summary>mat4 array uniform. Each Stride matrix is transposed for GLSL, so it multiplies like in vvvv.</summary>
        /// <param name="name">Name of the array member in the shader's uniform block.</param>
        /// <param name="values">One value per element. Elements past the length of the array in the shader are ignored, missing ones
        /// are 0.</param>
        [Smell(SymbolSmell.Advanced)]
        public static Uniform Matrix(string name, Spread<Matrix>? values) => Uniform.Array(name, values);
    }
}
