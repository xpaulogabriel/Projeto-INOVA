using InovaLog.ViewModels;

namespace InovaLog.Views;

public partial class NovoVeiculoPage : ContentPage
{
    private readonly NovoVeiculoViewModel _viewModel;

    public NovoVeiculoPage(NovoVeiculoViewModel viewModel)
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