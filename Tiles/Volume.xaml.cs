using System;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ControlCenter.Services;

namespace ControlCenter.Tiles
{
    /// <summary>Master volume slider + mute checkbox for the default playback device.</summary>
    public partial class Volume : TileBase
    {
        private readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        private readonly DispatcherTimer ding = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        private bool updating;

        private static readonly BitmapImage VolumeIcon = new BitmapImage(new Uri("pack://application:,,,/Assets/Icons/volume.png"));
        private static readonly BitmapImage MuteIcon = new BitmapImage(new Uri("pack://application:,,,/Assets/Icons/VolumeMute.png"));

        private void UpdateIcon() { icon.Source = muteCheck.IsChecked == true ? MuteIcon : VolumeIcon; }

        public Volume()
        {
            InitializeComponent();
            Title = "Volume";

            iconButton.Click += delegate { ControlPanel.Open(ControlPanel.Sound); };
            slider.ValueChanged += Slider_ValueChanged;
            muteCheck.Click += MuteCheck_Click;
            poll.Tick += delegate { Refresh(); };
            ding.Tick += delegate { ding.Stop(); System.Media.SystemSounds.Beep.Play(); };
        }

        protected override void OnTileShown() { Refresh(); poll.Start(); }
        protected override void OnTileHidden() { poll.Stop(); ding.Stop(); }

        /// <summary>Follows changes made elsewhere (keyboard keys, tray mixer).</summary>
        private void Refresh()
        {
            if (slider.IsMouseCaptureWithin) return;

            float volume; bool muted;
            bool ok = AudioEndpoint.TryGet(out volume, out muted);

            updating = true;
            slider.IsEnabled = muteCheck.IsEnabled = ok;
            if (ok)
            {
                slider.Value = Math.Round(volume * 100);
                muteCheck.IsChecked = muted;
            }
            UpdateIcon();
            updating = false;
        }

        private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (updating) return;

            AudioEndpoint.SetVolume((float)(slider.Value / 100.0));

            // Play the default sound once the slider settles, so a drag doesn't machine-gun it.
            ding.Stop();
            ding.Start();

            // Moving the slider while muted unmutes, like the Windows mixer.
            if (muteCheck.IsChecked == true)
            {
                AudioEndpoint.SetMute(false);
                muteCheck.IsChecked = false;
                UpdateIcon();
            }
        }

        private void MuteCheck_Click(object sender, RoutedEventArgs e)
        {
            AudioEndpoint.SetMute(muteCheck.IsChecked == true);
            UpdateIcon();
        }
    }
}
