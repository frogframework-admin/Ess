using EssApp.ViewModels;

namespace EssApp.Views;

public partial class NewOvertimePage : ContentPage
{
    private readonly NewOvertimeViewModel _vm;

    public NewOvertimePage(NewOvertimeViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
