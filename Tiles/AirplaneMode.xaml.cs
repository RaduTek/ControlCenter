using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ControlCenter.Services;

namespace ControlCenter.Tiles
{
    /// <summary>
    /// Airplane mode on/off. Windows turns every radio off (or restores them) itself, so the Wi-Fi and Bluetooth
    /// tiles simply pick the change up on their next poll. The calls block, so they run off the UI thread.
    /// </summary>
    public partial class AirplaneMode : TileBase
    {
        private readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private bool busy;      // a toggle is in flight
        private bool polling;   // a state read is in flight

        public AirplaneMode()
        {
            InitializeComponent();
            Title = "Airplane Mode";
            iconButton.Click += delegate { ControlPanel.Open(ControlPanel.Network); };
            toggle.Click += Toggle_Click;
            poll.Tick += delegate { Refresh(); };
            ShowState(null, null);
        }

        protected override void OnTileShown() { Refresh(); poll.Start(); }
        protected override void OnTileHidden() { poll.Stop(); }

        private static bool? ReadState(out string error)
        {
            error = null;
            try { return RadioManager.GetAirplaneMode(); }
            catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; return null; }
        }

        private void Refresh()
        {
            if (busy || polling) return;
            polling = true;
            Task.Factory.StartNew(() => { string error; bool? on = ReadState(out error); return Tuple.Create(on, error); })
                .ContinueWith(t =>
                {
                    polling = false;
                    if (!busy && !t.IsFaulted) ShowState(t.Result.Item1, t.Result.Item2);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void Toggle_Click(object sender, RoutedEventArgs e)
        {
            bool on = toggle.IsChecked == true;
            busy = true;

            Task.Factory.StartNew(() =>
                {
                    string error;
                    try { RadioManager.SetAirplaneMode(on); } catch (Exception) { }   // the state read below shows the outcome
                    bool? now = ReadState(out error);
                    return Tuple.Create(now, error);
                })
                .ContinueWith(t =>
                {
                    busy = false;
                    if (!t.IsFaulted) ShowState(t.Result.Item1, t.Result.Item2);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <param name="airplane">null when Radio Management is unavailable.</param>
        private void ShowState(bool? airplane, string error)
        {
            toggle.IsEnabled = airplane.HasValue;
            toggle.IsChecked = airplane == true;
            status.ToolTip = airplane.HasValue ? null : error;
            status.Text = !airplane.HasValue ? "Not supported on this system"
                        : airplane.Value ? "Airplane mode enabled"
                        : "Airplane mode disabled";
        }
    }
}
