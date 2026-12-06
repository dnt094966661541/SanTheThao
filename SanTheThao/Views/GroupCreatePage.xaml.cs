using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class GroupCreatePage : ContentPage
{
    private readonly GroupCreateViewModel _vm;

    public GroupCreatePage(GroupCreateViewModel vm)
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