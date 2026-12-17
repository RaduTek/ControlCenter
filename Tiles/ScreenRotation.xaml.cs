using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ControlCenter.Services;

namespace ControlCenter.Tiles
{
    /// <summary>
    /// Auto-rotate checkbox (only on devices with an orientation sensor) + rotate button.
    /// Without a sensor the current orientation is shown instead of the checkbox.
    /// </summary>
    public partial class ScreenRotation : TileBase
    {
        private readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly bool hasAuto;
        private bool busy;

        public ScreenRotation()
        {
            InitializeComponent();
            Title = "Screen Rotation";

            hasAuto = DisplayService.HasAutoRotation();
            autoCheck.Visibility = hasAuto ? Visibility.Visible : Visibility.Collapsed;
            orientationText.Visibility = hasAuto ? Visibility.Collapsed : Visibility.Visible;
            rotateButton.IsEnabled = !hasAuto;

            iconButton.Click += delegate { ControlPanel.Open(ControlPanel.Display); };
            autoCheck.Click += AutoCheck_Click;
            rotateButton.Click += RotateButton_Click;
            poll.Tick += delegate { Refresh(); };
        }

        protected override void OnTileShown() { Refresh(); poll.Start(); }
        protected override void OnTileHidden() { poll.Stop(); }

        private void Refresh()
        {
            if (busy) return;

            if (hasAuto)
            {
                bool auto = DisplayService.GetAutoRotation();
                autoCheck.IsChecked = auto;
                // Like Windows, a locked orientation is the only time manual rotation makes sense.
                rotateButton.IsEnabled = !auto;
            }
            UpdateOrientationText(DisplayService.GetOrientation());
        }

        private void UpdateOrientationText(int orientation)
        {
            switch (orientation)
            {
                case 0: orientationText.Text = "Primary Landscape"; break;
                case 1: orientationText.Text = "Primary Portrait"; break;
                case 2: orientationText.Text = "Secondary Landscape"; break;
                case 3: orientationText.Text = "Secondary Portrait"; break;
                default: orientationText.Text = "Unknown orientation"; break;
            }
        }

        private void AutoCheck_Click(object sender, RoutedEventArgs e)
        {
            bool on = autoCheck.IsChecked == true;
            rotateButton.IsEnabled = !on;
            if (!DisplayService.SetAutoRotationEnabled(on))
            {
                // Couldn't change it: show the real state again.
                autoCheck.IsChecked = DisplayService.GetAutoRotation();
                rotateButton.IsEnabled = autoCheck.IsChecked != true;
            }
        }

        private void RotateButton_Click(object sender, RoutedEventArgs e)
        {
            int current = DisplayService.GetOrientation();
            if (current < 0) return;

            busy = true;
            rotateButton.IsEnabled = false;
            Task.Factory.StartNew(() => DisplayService.SetOrientation((current + 1) % 4))
                .ContinueWith(t =>
                {
                    busy = false;
                    rotateButton.IsEnabled = !hasAuto || autoCheck.IsChecked != true;
                    Refresh();
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }
    }
}
