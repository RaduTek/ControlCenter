using System;
using System.Windows;
using System.Windows.Media.Animation;
using ControlCenter.Services;

namespace ControlCenter.Tiles
{
    /// <summary>
    /// Auto-rotate checkbox + rotate button. MOCK-UP: only the icon turns. Wire SetOrientation to
    /// ChangeDisplaySettingsEx and SetAutoRotate to the rotation-lock setting when this tile goes live.
    /// </summary>
    public partial class ScreenRotation : TileBase
    {
        private int orientation;   // 0, 90, 180, 270 degrees (mock device state)

        public ScreenRotation()
        {
            InitializeComponent();
            Title = "Screen Rotation";

            iconButton.Click += delegate { ControlPanel.Open(ControlPanel.Display); };
            autoCheck.Click += delegate { SetAutoRotate(autoCheck.IsChecked == true); };
            rotateButton.Click += delegate { SetOrientation((orientation + 90) % 360); };
            autoCheck.IsChecked = true;
            SetAutoRotate(true);
        }

        private void SetAutoRotate(bool on)
        {
            // Like Windows, a locked orientation is the only time manual rotation makes sense.
            rotateButton.IsEnabled = !on;
        }

        private void SetOrientation(int degrees)
        {
            int previous = orientation;
            orientation = degrees;

            double from = previous;
            double to = degrees == 0 && previous == 270 ? 360 : degrees;   // keep turning forward
            var anim = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(220));
            iconRotation.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, anim);
        }
    }
}
