using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class SessionPayPage : ContentPage
{
    private readonly SessionPayViewModel _vm;

    public SessionPayPage(SessionPayViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        BindingContext = vm;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _vm.Stop();
    }
}