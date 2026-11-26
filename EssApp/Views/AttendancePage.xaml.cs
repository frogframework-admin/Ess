using EssApp.ViewModels;

namespace EssApp.Views;

public partial class AttendancePage : ContentPage
{
    private readonly AttendanceViewModel _vm;

    public AttendancePage(AttendanceViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _vm.StartClock();
        await _vm.LoadAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _vm.StopClock();
    }
}
