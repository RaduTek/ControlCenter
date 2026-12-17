using System;
using System.Windows;
using System.Windows.Media.Imaging;
using ControlCenter.Services;

namespace ControlCenter.Tiles
{
    /// <summary>
    /// Wireless on/off toggle. MOCK-UP: the state lives only in this control. Replace SetRadio/GetRadio
    /// with the real radio API (e.g. Windows.Devices.Radios) when wiring this tile up.
    /// </summary>
    public partial class Wireless : TileBase
    {
        private bool radioOn = true;   // mock device state

        public Wireless()
        {
            InitializeComponent();
            Title = "Wireless";
            iconButton.Click += delegate { ControlPanel.Open(ControlPanel.Network); };
            toggle.Click += Toggle_Click;
            ShowState();
        }

        protected override void OnTileShown() { radioOn = GetRadio(); ShowState(); }

        private bool GetRadio() { return radioOn; }
        private void SetRadio(bool on) { radioOn = on; }

        private void Toggle_Click(object sender, RoutedEventArgs e)
        {
            SetRadio(toggle.IsChecked == true);
            ShowState();
        }

        private void ShowState()
        {
            toggle.IsChecked = radioOn;
            status.Text = radioOn ? "Radio is on" : "Radio is off";
            // MOCK-UP: no real signal strength yet; full bars when on, none when off.
            int bars = radioOn ? 5 : 0;
            icon.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/Icons/wireless_" + bars + ".png"));
        }
    }
}
