using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class TeamsPage : ContentPage
{
    private readonly TeamsViewModel _vm;

    public TeamsPage(TeamsViewModel vm)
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