using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ControlCenter.Services;

namespace ControlCenter.Tiles
{
    /// <summary>Battery status plus a power plan selector.</summary>
    public partial class Power : TileBase
    {
        private static readonly Dictionary<string, ImageSource> IconCache = new Dictionary<string, ImageSource>();

        private readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        private bool updating;
        private bool busy;

        public Power()
        {
            InitializeComponent();
            Title = "Power";

            iconButton.Click += delegate { ControlPanel.Open(ControlPanel.PowerOptions); };

            poll.Tick += delegate { Refresh(); };
            planCombo.SelectionChanged += PlanCombo_SelectionChanged;
        }

        protected override void OnTileShown() { Refresh(); poll.Start(); }
        protected override void OnTileHidden() { poll.Stop(); }

        private static ImageSource Icon(string name)
        {
            ImageSource img;
            if (!IconCache.TryGetValue(name, out img))
            {
                var bmp = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/Icons/" + name + ".png"));
                bmp.Freeze();
                IconCache[name] = img = bmp;
            }
            return img;
        }

        /// <summary>battery_NNN[_charging], with NNN the charge rounded to the nearest 10%.</summary>
        private static string BatteryIconName(int percent, bool charging)
        {
            int level = (int)Math.Round(percent / 10.0) * 10;
            return "battery_" + level.ToString("000") + (charging ? "_charging" : "");
        }

        private void Refresh()
        {
            ShowBattery(PowerService.GetBattery());

            if (busy || planCombo.IsDropDownOpen) return;
            busy = true;
            Task.Factory.StartNew(() => PowerService.GetPlans())
                .ContinueWith(t =>
                {
                    busy = false;
                    if (t.IsFaulted || planCombo.IsDropDownOpen) return;
                    ShowPlans(t.Result);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void ShowBattery(BatteryInfo b)
        {
            if (!b.HasBattery)
            {
                icon.Source = Icon(BatteryIconName(100, false));
                percentText.Text = "No battery";
                stateText.Text = b.PluggedIn ? "Plugged in" : "Running on AC power";
                return;
            }

            icon.Source = Icon(BatteryIconName(b.Percent, b.Charging));

            percentText.Text = b.Percent + (b.Charging ? "% complete" : "% remaining");
            stateText.Text = b.Charging ? "Charging" : b.PluggedIn ? "Plugged in" : "On battery";
        }

        private void ShowPlans(List<PowerPlan> plans)
        {
            updating = true;
            planCombo.ItemsSource = plans;
            planCombo.SelectedItem = plans.FirstOrDefault(p => p.IsActive);
            planCombo.IsEnabled = plans.Count > 0;
            updating = false;
        }

        private void PlanCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (updating) return;
            var plan = planCombo.SelectedItem as PowerPlan;
            if (plan == null) return;
            Task.Factory.StartNew(() => PowerService.SetActivePlan(plan.Id));
        }
    }
}
