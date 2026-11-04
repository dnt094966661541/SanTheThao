using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class PaymentPage : ContentPage
{
    private readonly PaymentViewModel _vm;

    public PaymentPage(PaymentViewModel vm)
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