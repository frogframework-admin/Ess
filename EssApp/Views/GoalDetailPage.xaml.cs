using EssApp.ViewModels;

namespace EssApp.Views;

public partial class GoalDetailPage : ContentPage
{
    public GoalDetailPage(GoalDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
