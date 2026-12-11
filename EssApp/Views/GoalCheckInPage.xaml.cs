using EssApp.ViewModels;

namespace EssApp.Views;

public partial class GoalCheckInPage : ContentPage
{
    public GoalCheckInPage(GoalCheckInViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
