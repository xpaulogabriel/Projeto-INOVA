using InovaLog.ViewModels;

namespace InovaLog.Views;

public partial class GastoEstradaPage : ContentPage
{
    private readonly GastoEstradaViewModel _viewModel;

    public GastoEstradaPage(GastoEstradaViewModel viewModel)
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