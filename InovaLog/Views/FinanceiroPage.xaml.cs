using InovaLog.ViewModels;

namespace InovaLog.Views;

public partial class FinanceiroPage : ContentPage
{
    private readonly FinanceiroViewModel _viewModel;

    public FinanceiroPage(FinanceiroViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.CarregarDadosAsync();
        await Task.Delay(80);
        _viewModel.ReaplicarGrafico();
    }

    private void OnExtratoTapped(object? sender, TappedEventArgs e) => MostrarAba(0);
    private void OnFinanciamentosTapped(object? sender, TappedEventArgs e) => MostrarAba(1);
    private void OnProjecoesTapped(object? sender, TappedEventArgs e) => MostrarAba(2);

    private void MostrarAba(int aba)
    {
        ConteudoResumo.IsVisible = aba == 0;
        ConteudoFinanciamentos.IsVisible = aba == 1;
        ConteudoProjecoes.IsVisible = aba == 2;

        ConfigurarAba(AbaExtrato, aba == 0);
        ConfigurarAba(AbaFinanciamentos, aba == 1);
        ConfigurarAba(AbaProjecoes, aba == 2);
    }

    private static void ConfigurarAba(Border aba, bool selecionada)
    {
        aba.BackgroundColor = selecionada ? Color.FromArgb("#1675F8") : Colors.White;
        aba.Stroke = selecionada ? Colors.Transparent : Color.FromArgb("#E2E8F0");

        if (aba.Content is Label texto)
        {
            texto.TextColor = selecionada ? Colors.White : Color.FromArgb("#64748B");
            texto.FontFamily = selecionada ? "PoppinsSemiBold" : "PoppinsMedium";
        }
    }

    private async void OnNovoLancamentoClicked(object? sender, EventArgs e)
        => await Shell.Current.GoToAsync(nameof(NovaDespesaPag));

    private async void OnNovaDividaClicked(object? sender, EventArgs e)
        => await Shell.Current.GoToAsync(nameof(NovaDividaPage));

    private void OnDarBaixaClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is MovimentacaoItem item)
            _viewModel.DarBaixaCommand.Execute(item);
    }

    private void OnInspecionarTransacaoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is MovimentacaoItem item)
            _viewModel.InspecionarTransacaoCommand.Execute(item);
    }

    private void OnEditarTransacaoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is MovimentacaoItem item)
            _viewModel.EditarTransacaoCommand.Execute(item);
    }

    private void OnExcluirTransacaoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is MovimentacaoItem item)
            _viewModel.ExcluirTransacaoCommand.Execute(item);
    }

    private void OnReativarTransacaoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is MovimentacaoItem item)
            _viewModel.ReativarTransacaoCommand.Execute(item);
    }

    private void OnExcluirDefinitivoTransacaoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is MovimentacaoItem item)
            _viewModel.ExcluirDefinitivoTransacaoCommand.Execute(item);
    }

    private void OnPagarParcelaClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is ParcelaFinanciamentoItem parcela)
            _viewModel.PagarParcelaCommand.Execute(parcela);
    }

    private void OnExcluirFinanciamentoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is FinanciamentoItem item)
            _viewModel.ExcluirFinanciamentoCommand.Execute(item);
    }
    private void OnQuitarAntecipadoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is FinanciamentoItem item)
            _viewModel.QuitarAntecipadoCommand.Execute(item);
    }

    private void OnReativarFinanciamentoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is FinanciamentoItem item)
            _viewModel.ReativarFinanciamentoCommand.Execute(item);
    }

    private void OnExcluirDefinitivoFinanciamentoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is FinanciamentoItem item)
            _viewModel.ExcluirDefinitivoFinanciamentoCommand.Execute(item);
    }
}