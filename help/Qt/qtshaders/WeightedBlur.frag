#version 440
// @category Qt.Elements.Shaders.Examples
// @padding radius
// @tags blur, weights, array, spread, kernel
// @summary Blurs the Input along one direction with the weights of a spread. Sample 0 is the center,
//   the following ones lie further out on both sides.

// Example of a uniform array: "float weights[8]" becomes the pin "Weights", a spread of float.
// The spread has no @default (the pin starts as an empty spread); missing weights are 0, a spread with more than 8
// values is cut off. Without any weight every weight is 0 and the picture goes black: fill the pin with e.g. a
// spread of 8 values 1, 0.8, 0.6, ... and the shader divides by their sum.
// The annotations min and max would apply to every weight of the spread (limits of the pad only).
// "Direction" is the step between two samples; "Radius" is the distance of the last sample in DIP (the pin named by
// the padding annotation, so the node also works in an effect chain, see RGBSplit.frag).

layout(location = 0) in vec2 qt_TexCoord0;
layout(location = 0) out vec4 fragColor;

layout(std140, binding = 0) uniform buf {
    mat4 qt_Matrix;
    float qt_Opacity;

    vec2 texelSize; // set by VL.Qt, no pin
    float dpr;      // set by VL.Qt, no pin

    // @summary Distance of the outermost sample in DIP.
    // @default 12
    // @min 0
    float radius;

    // @summary Direction of the blur; (1, 0) is horizontal, (0, 1) vertical.
    // @default 1, 0
    vec2 direction;

    // @summary Weight of each sample, the first one is the center. Any length up to 8.
    // @min 0
    float weights[8];
};

layout(binding = 1) uniform sampler2D source;

void main()
{
    // DIP -> pixels -> UV, spread over the 7 steps outward from the center
    vec2 delta = normalize(direction + vec2(1e-6)) * radius * dpr * texelSize / 7.0;

    vec4 sum = texture(source, qt_TexCoord0) * weights[0];
    float total = weights[0];
    for (int i = 1; i < 8; ++i) {
        sum += (texture(source, qt_TexCoord0 + delta * float(i)) + texture(source, qt_TexCoord0 - delta * float(i))) * weights[i];
        total += 2.0 * weights[i];
    }

    // The source is premultiplied and the weighted mean of premultiplied colors is premultiplied too.
    fragColor = (total > 0.0 ? sum / total : vec4(0.0)) * qt_Opacity;
}
