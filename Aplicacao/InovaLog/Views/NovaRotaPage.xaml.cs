using InovaLog.ViewModels;

namespace InovaLog.Views;

public partial class NovaRotaPage : ContentPage
{
    private readonly NovaRotaViewModel _viewModel;

    public NovaRotaPage(NovaRotaViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.InicializarAsync();
    }
}