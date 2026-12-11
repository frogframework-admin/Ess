using EssApp.ViewModels;

namespace EssApp.Views;

public partial class GoalListPage : ContentPage
{
    private readonly GoalListViewModel _vm;

    public GoalListPage(GoalListViewModel vm)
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
