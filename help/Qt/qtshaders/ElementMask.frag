#version 440
// @category Qt.Elements.Shaders.Examples
// @padding strength
// @tags element, mask, displace, sampler
// @summary Shifts the pixels of the Input by an element: its red channel moves in x, its green channel in y,
//   0.5 means no shift, and its alpha scales the shift.

// Example of an element as texture: "// @element" on a sampler2D makes the pin "Map" take an element (a Group
// works too, it is drawn over its own frame) instead of an image. The element is drawn into a texture that
// the shader reads like source; a "Map Sampler" pin next to it sets the filter and the address mode.
// The element annotation on a uniform that is not a sampler2D is ignored with a warning.
//
// The map is read with the texture coordinates of the shader, so it lines up with the element. Both textures are
// premultiplied: the map is divided by its alpha to get the straight red and green back.

layout(location = 0) in vec2 qt_TexCoord0;
layout(location = 0) out vec4 fragColor;

layout(std140, binding = 0) uniform buf {
    mat4 qt_Matrix;
    float qt_Opacity;

    vec2 texelSize; // set by VL.Qt, no pin
    float dpr;      // set by VL.Qt, no pin

    // @summary Largest shift in DIP, negative allowed. A map value of 0 or 1 moves the pixels by this.
    // @default 20
    float strength;
};

layout(binding = 1) uniform sampler2D source;

// @element
// @summary Element used as displacement map, e.g. a Group of colored shapes or a Text.
layout(binding = 2) uniform sampler2D map;

void main()
{
    vec4 m = texture(map, qt_TexCoord0);
    vec2 dir = m.a > 0.0 ? 2.0 * (m.rg / m.a - 0.5) : vec2(0.0);
    vec2 uv = qt_TexCoord0 + dir * m.a * strength * dpr * texelSize; // DIP -> pixels -> UV

    // samples outside the element are transparent
    vec4 c = (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) ? vec4(0.0) : texture(source, uv);
    fragColor = c * qt_Opacity;
}
