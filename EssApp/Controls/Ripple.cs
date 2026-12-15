namespace EssApp.Controls;

/// <summary>
/// Ripple sentuh native Android untuk <see cref="Border"/>.
/// Otomatis aktif pada Border yang punya TapGestureRecognizer; matikan per elemen dengan
/// ctl:Ripple.IsEnabled="False". Di platform selain Android properti ini diabaikan.
/// </summary>
public static class Ripple
{
    public static readonly BindableProperty IsEnabledProperty =
        BindableProperty.CreateAttached("IsEnabled", typeof(bool), typeof(Ripple), true);

    public static bool GetIsEnabled(BindableObject view) => (bool)view.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(BindableObject view, bool value) => view.SetValue(IsEnabledProperty, value);
}
