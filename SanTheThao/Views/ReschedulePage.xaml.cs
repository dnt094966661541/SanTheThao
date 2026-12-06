using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class ReschedulePage : ContentPage
{
    public ReschedulePage(RescheduleViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}