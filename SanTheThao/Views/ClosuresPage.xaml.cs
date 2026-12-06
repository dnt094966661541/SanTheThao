using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class ClosuresPage : ContentPage
{
    private readonly ClosuresViewModel _vm;

    public ClosuresPage(ClosuresViewModel vm)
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