using InovaLog.ViewModels;

namespace InovaLog.Views;

public partial class NovaDespesaPag : ContentPage
{
    private readonly NovaMovimentacaoViewModel _viewModel;

    public NovaDespesaPag(NovaMovimentacaoViewModel viewModel)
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