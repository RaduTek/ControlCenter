using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ControlCenter.Services;

namespace ControlCenter.Tiles
{
    /// <summary>Wi-Fi on/off toggle, showing the connected network and its signal strength.</summary>
    public partial class Wireless : TileBase
    {
        private readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private bool busy;
        private int shownBars = -1;

        public Wireless()
        {
            InitializeComponent();
            Title = "Wi-Fi";
            iconButton.Click += delegate { ControlPanel.Open(ControlPanel.Network); };
            toggle.Click += Toggle_Click;
            poll.Tick += delegate { Refresh(); };
        }

        protected override void OnTileShown() { Refresh(); poll.Start(); }
        protected override void OnTileHidden() { poll.Stop(); }

        private void Refresh()
        {
            if (busy) return;
            ShowState(WifiService.GetStatus());
        }

        private void Toggle_Click(object sender, RoutedEventArgs e)
        {
            bool on = toggle.IsChecked == true;
            busy = true;
            ShowTexts(null, on ? "Turning on..." : "Turning off...");

            Task.Factory.StartNew(() => WifiService.SetRadio(on))
                .ContinueWith(t =>
                {
                    busy = false;
                    Refresh();
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void ShowState(WifiStatus s)
        {
            toggle.IsEnabled = s.Present && !s.HardwareOff;
            toggle.IsChecked = s.RadioOn;

            // Primary row: only the network name. Secondary row: connection state and every other message.
            int bars = 0;
            status.ToolTip = null;
            if (!s.Present) ShowTexts(null, "No Wi-Fi adapter");
            else if (s.HardwareOff) ShowTexts(null, "Turned off by hardware switch");
            else if (!s.RadioOn) ShowTexts(null, "Wi-Fi is off");
            else if (s.Ssid == null) ShowTexts(null, "Not connected");
            else
            {
                ShowTexts(s.Ssid, "Connected");
                status.ToolTip = "Signal strength: " + s.Quality + "%";
                bars = Math.Max(1, Math.Min(5, (s.Quality + 19) / 20));
            }

            if (bars != shownBars)
            {
                shownBars = bars;
                icon.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/Icons/wireless_" + bars + ".png"));
            }
        }

        private void ShowTexts(string primary, string secondary)
        {
            status.Text = primary ?? string.Empty;
            status.Visibility = string.IsNullOrEmpty(primary) ? Visibility.Collapsed : Visibility.Visible;
            detail.Text = secondary ?? string.Empty;
        }
    }
}
