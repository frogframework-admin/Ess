using EssApp.ViewModels;

namespace EssApp.Views;

public partial class FeedbackListPage : ContentPage
{
    private readonly FeedbackListViewModel _vm;

    public FeedbackListPage(FeedbackListViewModel vm)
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
