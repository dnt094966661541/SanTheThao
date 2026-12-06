using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class PriceRulesPage : ContentPage
{
    private readonly PriceRulesViewModel _vm;

    public PriceRulesPage(PriceRulesViewModel vm)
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