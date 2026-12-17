using System;
using System.Windows;
using System.Windows.Controls;

namespace ControlCenter.Controls
{
    /// <summary>Attached property the Tile style reads to show the name in the tile footer.</summary>
    public static class TileChrome
    {
        public static readonly DependencyProperty TitleProperty = DependencyProperty.RegisterAttached(
            "Title", typeof(string), typeof(TileChrome), new FrameworkPropertyMetadata(string.Empty));

        public static string GetTitle(DependencyObject d) { return (string)d.GetValue(TitleProperty); }
        public static void SetTitle(DependencyObject d, string value) { d.SetValue(TitleProperty, value); }
    }
}

namespace ControlCenter.Tiles
{
    using ControlCenter.Controls;

    /// <summary>
    /// Base class for every control tile. A tile owns its own state and logic; the main window only
    /// creates it, places it, and removes it. Tiles start work in OnTileShown and stop in OnTileHidden,
    /// so a tile that has been removed from the window costs nothing.
    /// </summary>
    public abstract class TileBase : UserControl
    {
        protected TileBase()
        {
            Style = (Style)Application.Current.FindResource("Tile");
            Loaded += delegate { OnTileShown(); };
            Unloaded += delegate { OnTileHidden(); };
        }

        public string Title
        {
            get { return TileChrome.GetTitle(this); }
            set { TileChrome.SetTitle(this, value); }
        }

        /// <summary>Called when the tile is added to the window: refresh state, start timers.</summary>
        protected virtual void OnTileShown() { }

        /// <summary>Called when the tile leaves the window: stop timers, release resources.</summary>
        protected virtual void OnTileHidden() { }
    }
}
