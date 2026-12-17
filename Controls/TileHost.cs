using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ControlCenter.Tiles;

namespace ControlCenter.Controls
{
    /// <summary>
    /// Wraps one tile in the main window. In customize mode it covers the tile with an overlay
    /// (so the tile's own controls stop responding), offers a remove button, and acts as a drag source.
    /// </summary>
    public class TileHost : Grid
    {
        private static readonly Brush Accent = Freeze(new SolidColorBrush(Color.FromRgb(0x3B, 0x8F, 0xD0)));

        private readonly Border overlay;
        private readonly Rectangle dropMark;
        private Point dragStart;
        private bool pressed;

        public TileInfo Info { get; private set; }

        /// <summary>Raised when the user clicks the remove button.</summary>
        public event Action<TileHost> RemoveRequested;

        public TileHost(TileInfo info)
        {
            Info = info;
            Children.Add(info.Create());

            overlay = new Border
            {
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(2),
                CornerRadius = new CornerRadius(2),
                BorderThickness = new Thickness(2),
                BorderBrush = Accent,
                Background = new SolidColorBrush(Color.FromArgb(0x38, 0x3B, 0x8F, 0xD0)),
                Cursor = Cursors.SizeAll
            };
            overlay.MouseLeftButtonDown += Overlay_MouseLeftButtonDown;
            overlay.MouseMove += Overlay_MouseMove;
            overlay.MouseLeftButtonUp += delegate { pressed = false; };
            Children.Add(overlay);

            var remove = new Button
            {
                Style = (Style)Application.Current.FindResource("TileCloseButton"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 6, 6, 0),
                Cursor = Cursors.Arrow,
                ToolTip = "Remove " + info.Name
            };
            remove.Click += delegate { if (RemoveRequested != null) RemoveRequested(this); };
            overlay.Child = remove;

            dropMark = new Rectangle
            {
                Width = 4,
                Fill = Accent,
                Margin = new Thickness(0, 2, 0, 2),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            Children.Add(dropMark);
        }

        private static Brush Freeze(Brush b) { b.Freeze(); return b; }

        public bool IsEditing
        {
            get { return overlay.Visibility == Visibility.Visible; }
            set { overlay.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
        }

        /// <summary>Shows the insertion marker: -1 on the left edge, +1 on the right edge, 0 hides it.</summary>
        public void SetDropMark(int side)
        {
            dropMark.Visibility = side == 0 ? Visibility.Collapsed : Visibility.Visible;
            dropMark.HorizontalAlignment = side < 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        }

        private void Overlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // The remove button handles its own clicks, so only background presses arrive here.
            dragStart = e.GetPosition(this);
            pressed = true;
        }

        private void Overlay_MouseMove(object sender, MouseEventArgs e)
        {
            if (!pressed || e.LeftButton != MouseButtonState.Pressed) return;

            Vector moved = e.GetPosition(this) - dragStart;
            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;

            pressed = false;
            Opacity = 0.5;
            try { DragDrop.DoDragDrop(this, new DataObject(typeof(TileHost), this), DragDropEffects.Move); }
            finally { Opacity = 1; }
        }
    }
}
