using System;
using System.ComponentModel;
using VL.Core;
using VL.Core.Import;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// One axis of a variable font with its value, for the Variable Axes pin of TextStyle. An axis the font does not have is ignored.
    /// </summary>
    [ProcessNode(Name = "FontAxis", Category = Categories.Text)]
    public sealed class FontAxisNode : IDisposable
    {
        private FontAxis _axis;

        public FontAxisNode(NodeContext nodeContext)
        {
        }

        /// <param name="tag">Four-letter axis tag: "wght" (weight), "wdth" (width), "slnt" (slant), "opsz" (optical size), or a
        /// custom one in capitals. Another length is skipped.</param>
        /// <param name="value">Value on the axis, in the scale of the axis (wght 100..900, wdth in percent).</param>
        /// <returns>The axis. The same value as in the last frame while the pins did not change.</returns>
        [return: Pin(Name = "Output")]
        public FontAxis Update([DefaultValue("wght")] string tag, float value)
        {
            tag ??= string.Empty;
            if (_axis.Tag != tag || !_axis.Value.Equals(value))
                _axis = new FontAxis(tag, value);
            return _axis;
        }

        public void Dispose()
        {
        }
    }
}
