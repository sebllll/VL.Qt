using Stride.Core.Mathematics;
using VL.Lib.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Nodes;

namespace VL.Qt
{
    /// <summary>
    /// Calls <see cref="TextNode.Update"/> with the pin defaults of the node, so a test names only the pins it sets and a new
    /// pin of the node needs one edit here. Keep the defaults in step with the pin attributes of <c>TextNode.Update</c>.
    /// </summary>
    internal static class TextNodeCall
    {
        /// <summary>The result of <see cref="UpdateText"/>: the element and the output pins of the node.</summary>
        public readonly record struct Result(Element Element, Vector2 MeasuredSize, RectangleF SceneBounds);

        public static Result UpdateText(this TextNode node,
            Vector2? size = null, Matrix transform = default, RectangleAnchor anchor = RectangleAnchor.TopLeft,
            string text = "Text", string fontFamily = "", float fontSize = 0.12f, int weight = 400, bool italic = false,
            Color4? color = null, TextHorizontalAlignment horizontalAlignment = TextHorizontalAlignment.Left,
            VerticalAlignment verticalAlignment = VerticalAlignment.Top, TextWrap wrap = TextWrap.NoWrap,
            TextElide elide = TextElide.None, float lineHeight = 1, float letterSpacing = 0,
            TextAutofit autofit = TextAutofit.Fixed, TextRenderType renderType = TextRenderType.DistanceField, TextStyle? style = null,
            float opacity = 1, bool clip = false, bool debug = false, Interaction? interaction = null, Effect? effect = null,
            bool enabled = true, TextFormat format = TextFormat.PlainText, TextStyleSheet? textStyleSheet = null,
            RichText? richText = null)
        {
            var element = (Element)node.Update(size ?? new Vector2(1, 1), transform, anchor, text, fontFamily, fontSize, weight,
                italic, color ?? Color4.White, horizontalAlignment, verticalAlignment, wrap, elide, lineHeight, letterSpacing,
                autofit, renderType, style, format, textStyleSheet, richText, opacity, clip, debug, interaction, effect, enabled, out var measuredSize, out var sceneBounds);
            return new Result(element, measuredSize, sceneBounds);
        }
    }
}
