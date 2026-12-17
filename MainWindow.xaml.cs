using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ControlCenter.Controls;

namespace ControlCenter
{
    /// <summary>
    /// Hosts the tiles. It knows nothing about what a tile does, only how to create, order and remove them.
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            // Without desktop composition there is no glass to show through.
            if (!SystemParameters.IsGlassEnabled) Background = SystemColors.ControlBrush;

            LoadLayout();
            Closing += delegate { SaveLayout(); };
            Loaded += delegate { FitToContent(); };
        }

        /// <summary>
        /// SizeToContent also reserves room for a system title bar, which the custom chrome removes,
        /// so the window is sized by hand: grow or shrink by the gap between wanted and actual height.
        /// </summary>
        private void FitToContent()
        {
            root.UpdateLayout();
            root.Measure(new Size(root.ActualWidth, double.PositiveInfinity));
            double gap = root.DesiredSize.Height - root.ActualHeight;
            if (Math.Abs(gap) > 0.5) Height += gap;
        }

        /// <summary>Dragging anywhere on the glass (anything that isn't a tile or a control) moves the window.</summary>
        private void Glass_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.Handled || e.ButtonState != System.Windows.Input.MouseButtonState.Pressed) return;
            for (var d = e.OriginalSource as DependencyObject; d != null; d = GetParent(d))
                if (d is TileHost) return;
            try { DragMove(); } catch (InvalidOperationException) { }
        }

        private static DependencyObject GetParent(DependencyObject d)
        {
            return d is System.Windows.Media.Visual || d is System.Windows.Media.Media3D.Visual3D
                ? System.Windows.Media.VisualTreeHelper.GetParent(d)
                : LogicalTreeHelper.GetParent(d);
        }

        private IEnumerable<TileHost> Hosts { get { return tilePanel.Children.OfType<TileHost>(); } }

        #region Layout

        private void LoadLayout()
        {
            IEnumerable<string> ids = LayoutStore.Load() ?? TileCatalog.DefaultLayout;
            foreach (string id in ids.Distinct())
            {
                TileInfo info = TileCatalog.Find(id);
                if (info != null) AddTile(info);
            }
            UpdateEmptyHint();
        }

        private void SaveLayout()
        {
            LayoutStore.Save(Hosts.Select(h => h.Info.Id));
        }

        private void AddTile(TileInfo info)
        {
            var host = new TileHost(info) { IsEditing = customizeItem.IsChecked };
            host.RemoveRequested += RemoveTile;
            tilePanel.Children.Add(host);
        }

        private void RemoveTile(TileHost host)
        {
            tilePanel.Children.Remove(host);
            UpdateEmptyHint();
            SaveLayout();
            FitToContent();
        }

        private void UpdateEmptyHint()
        {
            emptyHint.Visibility = tilePanel.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void SetEditing(bool editing)
        {
            foreach (TileHost h in Hosts) h.IsEditing = editing;
            editBanner.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            if (customizeItem.IsChecked != editing) customizeItem.IsChecked = editing;
            FitToContent();
        }

        #endregion

        #region Menu

        private void MenuButton_Click(object sender, RoutedEventArgs e)
        {
            var menu = menuButton.ContextMenu;
            menu.PlacementTarget = menuButton;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Custom;
            // Always drop down from the button's bottom-left corner, even when Windows is set to
            // right-handed menu alignment (which would otherwise push the menu off to the left).
            menu.CustomPopupPlacementCallback = (popup, target, offset) => new[]
            {
                new System.Windows.Controls.Primitives.CustomPopupPlacement(
                    new Point(0, target.Height), System.Windows.Controls.Primitives.PopupPrimaryAxis.None)
            };
            menu.IsOpen = true;
        }

        private void CustomizeItem_Changed(object sender, RoutedEventArgs e)
        {
            SetEditing(customizeItem.IsChecked);
        }

        private void DoneButton_Click(object sender, RoutedEventArgs e)
        {
            SetEditing(false);
        }

        private void MainMenu_Opened(object sender, RoutedEventArgs e)
        {
            RebuildAddMenu();
        }

        /// <summary>Lists the tiles that are not on the window yet.</summary>
        private void RebuildAddMenu()
        {
            addItem.Items.Clear();
            var shown = new HashSet<string>(Hosts.Select(h => h.Info.Id));

            foreach (TileInfo info in TileCatalog.All.Where(t => !shown.Contains(t.Id)))
            {
                var item = new MenuItem { Header = info.Name };
                TileInfo captured = info;
                item.Click += delegate
                {
                    AddTile(captured);
                    UpdateEmptyHint();
                    SaveLayout();
                    FitToContent();
                };
                addItem.Items.Add(item);
            }

            if (addItem.Items.Count == 0)
                addItem.Items.Add(new MenuItem { Header = "All tiles are shown", IsEnabled = false });
        }

        private void ResetItem_Click(object sender, RoutedEventArgs e)
        {
            tilePanel.Children.Clear();
            foreach (string id in TileCatalog.DefaultLayout) AddTile(TileCatalog.Find(id));
            UpdateEmptyHint();
            SaveLayout();
            FitToContent();
        }

        private void ExitItem_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        #endregion

        #region Drag to reorder

        /// <summary>Finds the tile nearest the pointer and which side of it the dragged tile would land on.</summary>
        private TileHost FindDropTarget(DragEventArgs e, out bool after)
        {
            after = false;
            Point p = e.GetPosition(tilePanel);
            TileHost best = null;
            double bestDistance = double.MaxValue;

            foreach (TileHost h in Hosts)
            {
                Point origin = h.TranslatePoint(new Point(0, 0), tilePanel);
                var r = new Rect(origin, h.RenderSize);
                double dx = Math.Max(Math.Max(r.Left - p.X, 0), p.X - r.Right);
                double dy = Math.Max(Math.Max(r.Top - p.Y, 0), p.Y - r.Bottom);
                double d = dx * dx + dy * dy;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = h;
                    after = p.X > r.Left + r.Width / 2;
                }
            }
            return best;
        }

        private void ClearDropMarks()
        {
            foreach (TileHost h in Hosts) h.SetDropMark(0);
        }

        private void TilePanel_DragOver(object sender, DragEventArgs e)
        {
            var dragged = e.Data.GetData(typeof(TileHost)) as TileHost;
            e.Handled = true;
            ClearDropMarks();

            bool after = false;
            TileHost target = dragged == null ? null : FindDropTarget(e, out after);
            if (target == null || target == dragged) { e.Effects = DragDropEffects.None; return; }

            target.SetDropMark(after ? 1 : -1);
            e.Effects = DragDropEffects.Move;
        }

        private void TilePanel_DragLeave(object sender, DragEventArgs e)
        {
            ClearDropMarks();
        }

        private void TilePanel_Drop(object sender, DragEventArgs e)
        {
            ClearDropMarks();
            var dragged = e.Data.GetData(typeof(TileHost)) as TileHost;
            if (dragged == null) return;

            bool after;
            TileHost target = FindDropTarget(e, out after);
            if (target == null || target == dragged) return;

            tilePanel.Children.Remove(dragged);
            int index = tilePanel.Children.IndexOf(target) + (after ? 1 : 0);
            tilePanel.Children.Insert(index, dragged);
            SaveLayout();
            e.Handled = true;
        }

        #endregion
    }
}
