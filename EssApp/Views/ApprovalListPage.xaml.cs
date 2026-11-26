using EssApp.ViewModels;

namespace EssApp.Views;

public partial class ApprovalListPage : ContentPage
{
    private readonly ApprovalListViewModel _vm;

    public ApprovalListPage(ApprovalListViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadAsync();
    }
}
