using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Model;
using Path = VL.Lib.IO.Path;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Settings of the Qt window: icon, and position and size (on create, or live with Apply Bounds). Connect Output to the
    /// Window pin of Renderer. Title, Borderless and Fullscreen are pins of Renderer.
    /// </summary>
    [ProcessNode(Name = "WindowSettings", Category = Categories.Qt)]
    public sealed class WindowSettingsNode
    {
        private WindowSettings? _last;
        private Optional<string> _icon;
        private Optional<RectangleF> _bounds;
        private bool _applyBounds;

        /// <summary>Describes the window settings; the same instance as long as no input changes.</summary>
        /// <param name="icon">Icon of the window (title bar, taskbar, Alt-Tab): .ico, .png, .svg or anything Qt reads; a relative path is
        /// relative to the patch. Changes apply live; empty or unset shows the built-in default icon. A file that cannot be loaded keeps
        /// the default icon and shows a warning at the Renderer. Wayland: the icon comes from the app id and .desktop file, not from
        /// here.</param>
        /// <param name="bounds">Position and size of the window in DIP (position = outer top-left, size = client size, like Bounds of
        /// Renderer, which it wins over when set). Used when the window is created; while Apply Bounds is on, also moves and resizes
        /// the open window. Save Bounds still writes to the Bounds pin of Renderer.</param>
        /// <param name="applyBounds">While on, the open window is moved and resized to Bounds: once when switched on and whenever Bounds
        /// changes; moving the window by hand in between is kept until then. A maximized or minimized window returns to normal; while
        /// fullscreen, the window stays fullscreen and takes Bounds when leaving it. Needs Bounds set. Wayland: size only.</param>
        [return: Pin(Name = "Output")]
        public WindowSettings Update(
            [Pin(Visibility = PinVisibility.Optional)] Optional<Path> icon,
            [Pin(Visibility = PinVisibility.Optional)] Optional<RectangleF> bounds,
            [Pin(Visibility = PinVisibility.Optional)] bool applyBounds)
        {
            var iconPath = icon.HasValue ? new Optional<string>(icon.Value?.Value ?? "") : default;
            if (_last is null || !iconPath.Equals(_icon) || !bounds.Equals(_bounds) || applyBounds != _applyBounds)
            {
                _icon = iconPath;
                _bounds = bounds;
                _applyBounds = applyBounds;
                _last = new WindowSettings(iconPath, bounds, applyBounds);
            }
            return _last;
        }
    }
}
