using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ControlCenter.Services;

namespace ControlCenter.Tiles
{
    /// <summary>Display brightness slider + adaptive brightness ("Auto") checkbox.</summary>
    public partial class Brightness : TileBase
    {
        private readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private readonly DispatcherTimer apply = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        private bool updating;
        private bool busy;

        public Brightness()
        {
            InitializeComponent();
            Title = "Brightness";

            iconButton.Click += delegate { ControlPanel.Open(ControlPanel.Display); };
            slider.ValueChanged += Slider_ValueChanged;
            autoCheck.Click += AutoCheck_Click;
            poll.Tick += delegate { Refresh(); };
            apply.Tick += Apply_Tick;

            // Until the first query answers, nothing is available.
            slider.IsEnabled = false;
            autoCheck.IsEnabled = false;
        }

        protected override void OnTileShown() { Refresh(); poll.Start(); }
        protected override void OnTileHidden() { poll.Stop(); apply.Stop(); }

        /// <summary>WMI and powercfg are slow, so they run off the UI thread.</summary>
        private void Refresh()
        {
            if (busy || apply.IsEnabled || slider.IsMouseCaptureWithin) return;
            busy = true;

            Task.Factory.StartNew(() => new { Level = DisplayService.GetBrightness(), Auto = DisplayService.GetAutoBrightness() })
                .ContinueWith(t =>
                {
                    busy = false;
                    if (t.IsFaulted || apply.IsEnabled || slider.IsMouseCaptureWithin) return;

                    updating = true;
                    bool hasLevel = t.Result.Level >= 0;
                    slider.IsEnabled = hasLevel;
                    if (hasLevel) slider.Value = t.Result.Level;
                    slider.ToolTip = hasLevel ? null : "Brightness can't be controlled on this display.";

                    bool hasAuto = t.Result.Auto.HasValue;
                    autoCheck.Visibility = hasAuto ? Visibility.Visible : Visibility.Collapsed;
                    labelText.Visibility = hasAuto ? Visibility.Collapsed : Visibility.Visible;
                    autoCheck.IsEnabled = hasAuto;
                    autoCheck.IsChecked = t.Result.Auto ?? false;
                    updating = false;
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (updating) return;
            apply.Stop();   // coalesce a drag into a single WMI call
            apply.Start();
        }

        private void Apply_Tick(object sender, EventArgs e)
        {
            apply.Stop();
            int level = (int)Math.Round(slider.Value);
            Task.Factory.StartNew(() => DisplayService.SetBrightness(level));
        }

        private void AutoCheck_Click(object sender, RoutedEventArgs e)
        {
            bool on = autoCheck.IsChecked == true;
            Task.Factory.StartNew(() => DisplayService.SetAutoBrightness(on));
        }
    }
}
