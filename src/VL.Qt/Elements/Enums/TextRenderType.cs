namespace VL.Qt.Elements
{
    /// <summary>How the glyphs of a text are drawn.</summary>
    public enum TextRenderType
    {
        /// <summary>Smooth at every size and cheap to scale or animate. Very large text can lose sharp corners. The default.</summary>
        DistanceField = 0,
        /// <summary>Sharp outlines at any size, also when scaled up a lot. For static or rarely changing text: every change redraws every glyph,
        /// so for animated text or animated font axes use DistanceField.</summary>
        Curve = 1,
        /// <summary>The system's own text drawing with its hinting. Crisp for small text, best not animated or scaled.</summary>
        Native = 2,
    }
}
