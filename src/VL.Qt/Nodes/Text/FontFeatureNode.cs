using System;
using System.ComponentModel;
using VL.Core;
using VL.Core.Import;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// One OpenType feature of a font with its value, for the Features pin of TextStyle. A feature the font does not have is ignored.
    /// </summary>
    [ProcessNode(Name = "FontFeature", Category = Categories.Text)]
    public sealed class FontFeatureNode : IDisposable
    {
        private FontFeature _feature;

        public FontFeatureNode(NodeContext nodeContext)
        {
        }

        /// <param name="tag">Four-letter feature tag, e.g. "liga" (ligatures), "smcp" (small capitals), "tnum" (tabular numbers),
        /// "ss01" (stylistic set 1). Another length is skipped.</param>
        /// <param name="value">0 = off, 1 = on, higher values pick an alternate (features such as "salt").</param>
        /// <returns>The feature. The same value as in the last frame while the pins did not change.</returns>
        [return: Pin(Name = "Output")]
        public FontFeature Update([DefaultValue("liga")] string tag, [DefaultValue(1)] int value)
        {
            tag ??= string.Empty;
            if (_feature.Tag != tag || _feature.Value != value)
                _feature = new FontFeature(tag, value);
            return _feature;
        }

        public void Dispose()
        {
        }
    }
}
