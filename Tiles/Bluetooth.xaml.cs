using System.Windows;
using ControlCenter.Services;

namespace ControlCenter.Tiles
{
    /// <summary>
    /// Bluetooth on/off toggle. MOCK-UP: the state lives only in this control. Replace SetRadio/GetRadio
    /// with the real radio API (e.g. Windows.Devices.Radios) when wiring this tile up.
    /// </summary>
    public partial class Bluetooth : TileBase
    {
        private bool radioOn = true;   // mock device state

        public Bluetooth()
        {
            InitializeComponent();
            Title = "Bluetooth";
            iconButton.Click += delegate { ControlPanel.Open(ControlPanel.Bluetooth); };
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
        }
    }
}
