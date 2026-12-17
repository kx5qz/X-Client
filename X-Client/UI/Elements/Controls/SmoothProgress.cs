using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;

namespace XClient.UI.Elements.Controls
{
    public static class SmoothProgress
    {
        private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(XClient.Bootstrapper.ProgressUpdateInterval);

        public static readonly DependencyProperty ValueProperty = DependencyProperty.RegisterAttached(
            "Value", typeof(double), typeof(SmoothProgress), new PropertyMetadata(double.NaN, OnValueChanged));

        public static double GetValue(DependencyObject element) => (double)element.GetValue(ValueProperty);

        public static void SetValue(DependencyObject element, double value) => element.SetValue(ValueProperty, value);

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            double before = (double)e.OldValue;
            double value = (double)e.NewValue;

            if (d is not RangeBase bar || double.IsNaN(value))
                return;

            if (value > before && SystemParameters.ClientAreaAnimation)
            {
                bar.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(before, value, Duration));
                return;
            }

            bar.BeginAnimation(RangeBase.ValueProperty, null);
            bar.Value = value;
        }
    }
}
