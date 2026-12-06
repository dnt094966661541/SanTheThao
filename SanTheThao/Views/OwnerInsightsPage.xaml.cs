using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class OwnerInsightsPage : ContentPage
{
    private readonly OwnerInsightsViewModel _vm;

    public OwnerInsightsPage(OwnerInsightsViewModel vm)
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