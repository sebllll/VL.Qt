namespace VL.Qt.Shaders
{
    /// <summary>One uniform pin of a generated shader node.</summary>
    /// <param name="Name">Pin name: camelCase uniform name split into words ("pixelSize" → "Pixel Size").</param>
    /// <param name="UniformName">Name in the shader (key of the Uniform sent to QtNative and of the annotations).</param>
    /// <param name="Type">Pin type.</param>
    /// <param name="Default">
    /// Default as the CLR value of the pin type: float, Stride.Core.Mathematics.Vector2/3/4, Color4, int, bool, Matrix;
    /// null for Image. Without @default: GLSL zero (Matrix: identity, the VL default), @color: white.
    /// </param>
    /// <param name="Min">IOBox lower limit in the CLR type of the pin, null if not annotated.</param>
    /// <param name="Max">IOBox upper limit in the CLR type of the pin, null if not annotated.</param>
    /// <param name="Summary">@summary as pin help, null if not given.</param>
    /// <param name="IsOptional">@optional: the pin is hidden until shown (image pins: the image pin, its sampler pin is always hidden).</param>
    /// <param name="ArrayLength">
    /// Element count of a uniform array (float weights[8] → 8), 0 = no array. An array pin is a Spread of the element type
    /// (<paramref name="Type"/>), default the empty spread; <paramref name="Min"/> and <paramref name="Max"/> apply per element.
    /// </param>
    internal sealed record ShaderPin(
        string Name,
        string UniformName,
        ShaderPinType Type,
        object? Default,
        object? Min,
        object? Max,
        string? Summary,
        bool IsOptional = false,
        int ArrayLength = 0);
}
