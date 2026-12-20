using EssApp.ViewModels;

namespace EssApp.Views;

public partial class AnnouncementDetailPage : ContentPage
{
    public AnnouncementDetailPage(AnnouncementDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
