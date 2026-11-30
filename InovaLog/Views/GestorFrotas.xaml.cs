using InovaLog.ViewModels;

namespace InovaLog.Views;

public partial class GestorFrotasPage : ContentPage
{
    private readonly GestorFrotasViewModel _viewModel;
    private bool _carregandoTela;

    public GestorFrotasPage(GestorFrotasViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        _carregandoTela = true;
        await _viewModel.CarregarDadosAsync();
        _carregandoTela = false;
    }

    // =========================
    // ABAS
    // =========================

    private void OnVeiculosTapped(object? sender, TappedEventArgs e) => MostrarAba(0);
    private void OnRotasTapped(object? sender, TappedEventArgs e) => MostrarAba(1);
    private void OnPlanosTapped(object? sender, TappedEventArgs e) => MostrarAba(2);

    private void MostrarAba(int aba)
    {
        ConteudoVeiculos.IsVisible = aba == 0;
        ConteudoRotas.IsVisible = aba == 1;
        ConteudoPlanos.IsVisible = aba == 2;

        ConfigurarAba(AbaVeiculos, aba == 0);
        ConfigurarAba(AbaRotas, aba == 1);
        ConfigurarAba(AbaPlanos, aba == 2);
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

    // =========================
    // AÇÕES
    // =========================

    private void OnRotaSwitchToggled(object? sender, ToggledEventArgs e)
    {
        if (_carregandoTela) return;

        if ((sender as BindableObject)?.BindingContext is RotaItem rota)
        {
            if (rota.ModelOriginal.Ativo == e.Value) return;
            _viewModel.AlternarStatusRotaCommand.Execute(rota);
        }
    }

    private async void OnNovoVeiculoClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(NovoVeiculoPage));
    }

    private async void OnNovaRotaClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(NovaRotaPage));
    }

    private async void OnRegistrarServicoClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync($"{nameof(ManutencaoPlanoKmPage)}?TipoCadastro=servico&Modo=criar");
    }

    private void OnInspecionarVeiculoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is VeiculoItem veiculo)
            _viewModel.InspecionarVeiculoCommand.Execute(veiculo);
    }

    private void OnEditarVeiculoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is VeiculoItem veiculo)
            _viewModel.EditarVeiculoCommand.Execute(veiculo);
    }

    private void OnExcluirVeiculoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is VeiculoItem veiculo)
            _viewModel.ExcluirVeiculoCommand.Execute(veiculo);
    }

    private void OnInspecionarRotaClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is RotaItem rota)
            _viewModel.InspecionarRotaCommand.Execute(rota);
    }

    private void OnEditarRotaClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is RotaItem rota)
            _viewModel.EditarRotaCommand.Execute(rota);
    }

    private void OnExcluirRotaClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is RotaItem rota)
            _viewModel.ExcluirRotaCommand.Execute(rota);
    }

    private void OnInspecionarPlanoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is PlanoManutencaoItem plano)
            _viewModel.InspecionarPlanoCommand.Execute(plano);
    }

    private void OnEditarPlanoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is PlanoManutencaoItem plano)
            _viewModel.EditarPlanoCommand.Execute(plano);
    }

    private void OnExcluirPlanoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is PlanoManutencaoItem plano)
            _viewModel.ExcluirPlanoCommand.Execute(plano);
    }

    private void OnInspecionarHistoricoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is HistoricoManutencaoItem historico)
            _viewModel.InspecionarHistoricoCommand.Execute(historico);
    }

    private void OnEditarHistoricoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is HistoricoManutencaoItem historico)
            _viewModel.EditarHistoricoCommand.Execute(historico);
    }

    private void OnExcluirHistoricoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is HistoricoManutencaoItem historico)
            _viewModel.ExcluirHistoricoCommand.Execute(historico);
    }

    private async void OnNovoPlanoClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync($"{nameof(ManutencaoPlanoKmPage)}?TipoCadastro=plano&Modo=criar");
    }

    private void OnRegistrarExecucaoPlanoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is PlanoManutencaoItem plano)
            _viewModel.RegistrarExecucaoPlanoCommand.Execute(plano);
    }

    private void OnReativarVeiculoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is VeiculoItem item)
            _viewModel.ReativarVeiculoCommand.Execute(item);
    }

    private void OnExcluirDefinitivoVeiculoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is VeiculoItem item)
            _viewModel.ExcluirDefinitivoVeiculoCommand.Execute(item);
    }
}