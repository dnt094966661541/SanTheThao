using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class AdminRefundsPage : ContentPage
{
    private readonly AdminRefundsViewModel _vm;

    public AdminRefundsPage(AdminRefundsViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }
}