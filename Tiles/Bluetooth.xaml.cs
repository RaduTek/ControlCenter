using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ControlCenter.Services;

namespace ControlCenter.Tiles
{
    /// <summary>Bluetooth radio on/off toggle. Radio calls are blocking WinRT calls, so they run off the UI thread.</summary>
    public partial class Bluetooth : TileBase
    {
        private readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private bool busy;      // a toggle is in flight
        private bool polling;   // a state read is in flight

        public Bluetooth()
        {
            InitializeComponent();
            Title = "Bluetooth";
            iconButton.Click += delegate { ControlPanel.Open(ControlPanel.Bluetooth); };
            toggle.Click += Toggle_Click;
            poll.Tick += delegate { Refresh(); };
            ShowState(BluetoothState.Unsupported);
            status.Text = string.Empty;
        }

        protected override void OnTileShown() { Refresh(); poll.Start(); }
        protected override void OnTileHidden() { poll.Stop(); }

        private void Refresh()
        {
            if (busy || polling) return;
            polling = true;
            Task.Factory.StartNew(() => BluetoothService.GetState())
                .ContinueWith(t =>
                {
                    polling = false;
                    if (!busy) ShowState(t.IsFaulted ? BluetoothState.Unsupported : t.Result);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void Toggle_Click(object sender, RoutedEventArgs e)
        {
            bool on = toggle.IsChecked == true;
            busy = true;
            status.Text = on ? "Turning on..." : "Turning off...";

            Task.Factory.StartNew(() => { BluetoothService.SetEnabled(on); return BluetoothService.GetState(); })
                .ContinueWith(t =>
                {
                    busy = false;
                    ShowState(t.IsFaulted ? BluetoothState.Unsupported : t.Result);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void ShowState(BluetoothState state)
        {
            toggle.IsEnabled = state == BluetoothState.On || state == BluetoothState.Off;
            toggle.IsChecked = state == BluetoothState.On;
            status.ToolTip = state == BluetoothState.Unsupported ? BluetoothService.LastError : null;
            switch (state)
            {
                case BluetoothState.On: status.Text = "Bluetooth is on"; break;
                case BluetoothState.Off: status.Text = "Bluetooth is off"; break;
                case BluetoothState.NoAdapter: status.Text = "No Bluetooth adapter"; break;
                default: status.Text = "Not supported on this system"; break;
            }
        }
    }
}
