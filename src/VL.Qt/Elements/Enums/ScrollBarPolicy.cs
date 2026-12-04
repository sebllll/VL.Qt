namespace VL.Qt.Elements
{
    /// <summary>When a scroll view shows the scroll bar of an axis (Qt::ScrollBarPolicy).</summary>
    public enum ScrollBarPolicy
    {
        /// <summary>Only while the content is larger than the view along this axis.</summary>
        AsNeeded = 0,
        /// <summary>Never; the content can still be scrolled by wheel, touch or Scroll Position.</summary>
        AlwaysOff = 1,
        /// <summary>Always, also when everything fits.</summary>
        AlwaysOn = 2,
    }
}
