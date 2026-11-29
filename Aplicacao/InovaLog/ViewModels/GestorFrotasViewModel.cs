using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;
using InovaLog.Views;
using Microsoft.Maui.Graphics;

namespace InovaLog.ViewModels;

public partial class VeiculoItem : ObservableObject
{
    public string Id { get; init; } = string.Empty;
    public string Placa { get; init; } = string.Empty;
    public string MarcaModelo { get; init; } = string.Empty;
    public string CapacidadeTexto { get; init; } = string.Empty;
    public string HodometroTexto { get; init; } = string.Empty;
    public string MotoristaNome { get; init; } = string.Empty;
    public string AlertaCnh { get; init; } = string.Empty;
    public Veiculo ModelOriginal { get; init; } = null!;

    public bool TemMotorista => !string.IsNullOrWhiteSpace(MotoristaNome);
    public bool TemAlertaCnh => !string.IsNullOrWhiteSpace(AlertaCnh);
    public bool EhInativo => !(ModelOriginal?.Ativo ?? true);
    public bool EhAtivo => !EhInativo;

    [ObservableProperty] private string status = "Disponível";

    public Color CorFundoStatus => Status.ToLowerInvariant() switch
    {
        var s when s.Contains("viagem") || s.Contains("rota") => Color.FromArgb("#FFF7ED"),
        var s when s.Contains("manut") => Color.FromArgb("#FEE2E2"),
        var s when s.Contains("inativo") => Color.FromArgb("#F1F5F9"),
        _ => Color.FromArgb("#F0FDF4")
    };

    public Color CorTextoStatus => Status.ToLowerInvariant() switch
    {
        var s when s.Contains("viagem") || s.Contains("rota") => Color.FromArgb("#F59E0B"),
        var s when s.Contains("manut") => Color.FromArgb("#DC2626"),
        var s when s.Contains("inativo") => Color.FromArgb("#64748B"),
        _ => Color.FromArgb("#15803D")
    };

    partial void OnStatusChanged(string value)
    {
        OnPropertyChanged(nameof(CorFundoStatus));
        OnPropertyChanged(nameof(CorTextoStatus));
    }
}

public partial class RotaItem : ObservableObject
{
    public string Id { get; init; } = string.Empty;
    public string Nome { get; init; } = string.Empty;
    public string Trajeto { get; init; } = string.Empty;
    public string DistanciaTexto { get; init; } = string.Empty;
    public Rota ModelOriginal { get; init; } = null!;
    public string TipoRotaTexto { get; init; } = "CIDADES";
    public string EnderecoOrigemTexto { get; init; } = string.Empty;
    public string EnderecoDestinoTexto { get; init; } = string.Empty;

    public bool TemNome => !string.IsNullOrWhiteSpace(Nome);
    public bool TemEnderecos => !string.IsNullOrWhiteSpace(EnderecoOrigemTexto) || !string.IsNullOrWhiteSpace(EnderecoDestinoTexto);

    [ObservableProperty] private bool ativa = true;

    public string TextoStatus => Ativa ? "Rota ativa" : "Rota inativa";
    public string TextoSwitch => Ativa ? "ATIVA" : "INATIVA";
    public Color CorStatus => Ativa ? Color.FromArgb("#16A34A") : Color.FromArgb("#EF4444");

    partial void OnAtivaChanged(bool value)
    {
        OnPropertyChanged(nameof(TextoStatus));
        OnPropertyChanged(nameof(TextoSwitch));
        OnPropertyChanged(nameof(CorStatus));
    }
}

public class PlanoManutencaoItem
{
    public string Id { get; init; } = string.Empty;
    public string Titulo { get; init; } = string.Empty;
    public string Placa { get; init; } = string.Empty;
    public string KmAtualTexto { get; init; } = string.Empty;
    public string AlvoKmTexto { get; init; } = string.Empty;
    public string FaltamTexto { get; init; } = string.Empty;
    public Color CorFaixa { get; init; } = Color.FromArgb("#B45309");
    public Color CorFundoBadge { get; init; } = Color.FromArgb("#FFEDD5");
    public Color CorTextoBadge { get; init; } = Color.FromArgb("#C2410C");
    public PlanoManutencao ModelOriginal { get; init; } = null!;
}

public class HistoricoManutencaoItem
{
    public string Id { get; init; } = string.Empty;
    public string Descricao { get; init; } = string.Empty;
    public string Subtitulo { get; init; } = string.Empty;
    public string Oficina { get; init; } = string.Empty;
    public string TipoBadge { get; init; } = "PREVENTIVA";
    public Color CorFundoTipo { get; init; } = Color.FromArgb("#E0F2FE");
    public Color CorTextoTipo { get; init; } = Color.FromArgb("#2C63B1");
    public string CustoTexto { get; init; } = string.Empty;
    public HistoricoManutencao ModelOriginal { get; init; } = null!;
}

public partial class GestorFrotasViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");
    private const int TamanhoPaginaHistorico = 15;

    private readonly DatabaseService _db;
    private readonly Supabase.Client _supabaseClient;

    private List<VeiculoItem> _todosVeiculos = new();
    private List<RotaItem> _todasRotas = new();
    private List<HistoricoManutencaoItem> _todosHistoricos = new();
    private int _exibidosHistorico = TamanhoPaginaHistorico;

    public ObservableCollection<VeiculoItem> Veiculos { get; } = new();
    public ObservableCollection<RotaItem> Rotas { get; } = new();
    public ObservableCollection<PlanoManutencaoItem> Planos { get; } = new();
    public ObservableCollection<HistoricoManutencaoItem> Historicos { get; } = new();

    public List<string> OpcoesFiltroStatus { get; } = new() { "Todos", "Disponível", "Em viagem", "Manutenção", "Inativos" };

    [ObservableProperty] private string buscaVeiculo = string.Empty;
    [ObservableProperty] private string filtroStatusVeiculo = "Todos";
    [ObservableProperty] private string buscaRota = string.Empty;
    [ObservableProperty] private bool temMaisHistoricos;
    [ObservableProperty] private bool carregando;

    public GestorFrotasViewModel(DatabaseService db, Supabase.Client supabaseClient)
    {
        _db = db;
        _supabaseClient = supabaseClient;
    }

    partial void OnBuscaVeiculoChanged(string value) => AplicarFiltroVeiculos();
    partial void OnFiltroStatusVeiculoChanged(string value) => AplicarFiltroVeiculos();
    partial void OnBuscaRotaChanged(string value) => AplicarFiltroRotas();

    public async Task CarregarDadosAsync()
    {
        Carregando = true;
        try
        {
            if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet &&
                _supabaseClient.Auth.CurrentSession != null)
            {
                var respVeiculos = await _supabaseClient.From<Veiculo>().Get();
                var respRotas = await _supabaseClient.From<Rota>().Get();
                var respPlanos = await _supabaseClient.From<PlanoManutencao>().Get();
                var respHistoricos = await _supabaseClient.From<HistoricoManutencao>().Get();
                var respMotoristas = await _supabaseClient.From<Motorista>().Get();
                var respUsuarios = await _supabaseClient.From<Usuario>().Get();

                if (respVeiculos.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respVeiculos.Models);
                if (respRotas.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respRotas.Models);
                await _db.ReplaceAllSyncedAsync(respPlanos.Models);
                await _db.ReplaceAllSyncedAsync(respHistoricos.Models);
                if (respMotoristas.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respMotoristas.Models);
                if (respUsuarios.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respUsuarios.Models);
            }

            var veiculos = await _db.GetAllAsync<Veiculo>();
            var rotas = await _db.GetAllAsync<Rota>();
            var planos = await _db.GetAllAsync<PlanoManutencao>();
            var historicos = await _db.GetAllAsync<HistoricoManutencao>();
            var motoristas = (await _db.GetAllAsync<Motorista>()).ToDictionary(m => m.Id, m => m);
            var usuarios = (await _db.GetAllAsync<Usuario>()).ToDictionary(u => u.Id, u => u);

            var mapaVeiculos = veiculos.ToDictionary(v => v.Id, v => v);

            // 1. VEÍCULOS
            _todosVeiculos = new List<VeiculoItem>();
            foreach (var v in veiculos.OrderBy(x => x.Placa))
            {
                var nomeMotorista = string.Empty;
                var alertaCnh = string.Empty;

                if (!string.IsNullOrWhiteSpace(v.MotoristaResponsavelId) &&
                    motoristas.TryGetValue(v.MotoristaResponsavelId, out var mot))
                {
                    usuarios.TryGetValue(mot.UsuarioId, out var u);
                    nomeMotorista = u?.Nome ?? "Motorista vinculado";

                    if (mot.CnhValidade.HasValue)
                    {
                        var dias = (mot.CnhValidade.Value.Date - DateTime.Today).Days;
                        if (dias < 0)
                            alertaCnh = $"CNH vencida ({mot.CnhValidade.Value:dd/MM/yyyy})";
                        else if (dias <= 30)
                            alertaCnh = $"CNH vence em {dias} dia(s)";
                    }
                }

                _todosVeiculos.Add(new VeiculoItem
                {
                    Id = v.Id,
                    Placa = (v.Placa ?? string.Empty).ToUpperInvariant(),
                    MarcaModelo = $"{v.Marca} {v.Modelo}".Trim(),
                    CapacidadeTexto = $"{v.CapacidadeCarga.ToString("N0", Pt)} toneladas",
                    HodometroTexto = $"{(v.KmAcumulado ?? 0).ToString("N0", Pt)} KM",
                    MotoristaNome = nomeMotorista,
                    AlertaCnh = alertaCnh,
                    Status = string.IsNullOrWhiteSpace(v.Status) ? "Disponível" : v.Status,
                    ModelOriginal = v
                });
            }

            AplicarFiltroVeiculos();

            // 2. ROTAS PADRÃO
            _todasRotas = new List<RotaItem>();
            foreach (var r in rotas.OrderBy(x => x.Nome ?? x.CidadeOrigem))
            {
                var ehEnd = string.Equals(r.TipoRota, "ENDERECO", StringComparison.OrdinalIgnoreCase);

                var endOrigem = ehEnd
                    ? string.Join(" - ", new[] { r.EnderecoOrigem, r.CepOrigem }.Where(s => !string.IsNullOrWhiteSpace(s)))
                    : string.Empty;

                var endDestino = ehEnd
                    ? string.Join(" - ", new[] { r.EnderecoDestino, r.CepDestino }.Where(s => !string.IsNullOrWhiteSpace(s)))
                    : string.Empty;

                _todasRotas.Add(new RotaItem
                {
                    Id = r.Id,
                    Nome = r.Nome?.Trim() ?? string.Empty,
                    Trajeto = $"{r.CidadeOrigem} → {r.CidadeDestino}",
                    DistanciaTexto = $"{r.DistanciaEstimadaKm.ToString("N0", Pt)} KM",
                    TipoRotaTexto = ehEnd ? "ENDEREÇO" : "CIDADES",
                    EnderecoOrigemTexto = endOrigem,
                    EnderecoDestinoTexto = endDestino,
                    Ativa = r.Ativo ?? true,
                    ModelOriginal = r
                });
            }

            AplicarFiltroRotas();

            // 3. PLANOS PREVENTIVOS POR KM
            Planos.Clear();
            foreach (var p in planos.Where(x => x.Ativo ?? true))
            {
                mapaVeiculos.TryGetValue(p.VeiculoId ?? string.Empty, out var veic);
                var placa = veic?.Placa?.ToUpperInvariant() ?? "N/A";
                var kmAtual = veic?.KmAcumulado ?? 0m;
                var intervalo = p.IntervaloKm ?? 0m;
                var alertaKm = p.AlertaAntecipadoKm ?? 1000m;

                var ultima = historicos
                    .Where(h => h.PlanoManutencaoId == p.Id)
                    .OrderByDescending(h => h.KmRealizado)
                    .FirstOrDefault();

                var baseKm = ultima?.KmRealizado ?? p.KmBaseInicial ?? 0m;
                var alvoKm = intervalo > 0 ? baseKm + intervalo : kmAtual;
                var faltam = alvoKm - kmAtual;

                var vencido = faltam <= 0;
                var emAlerta = !vencido && faltam <= alertaKm;

                Planos.Add(new PlanoManutencaoItem
                {
                    Id = p.Id,
                    Titulo = p.Titulo,
                    Placa = placa,
                    KmAtualTexto = $"{kmAtual.ToString("N0", Pt)} KM",
                    AlvoKmTexto = $"Alvo: {alvoKm.ToString("N0", Pt)} KM",
                    FaltamTexto = vencido
                        ? $"Vencida há {Math.Abs(faltam).ToString("N0", Pt)} KM"
                        : $"Faltam {faltam.ToString("N0", Pt)} KM",
                    CorFaixa = vencido ? Color.FromArgb("#DC2626") : emAlerta ? Color.FromArgb("#B45309") : Color.FromArgb("#15803D"),
                    CorFundoBadge = vencido ? Color.FromArgb("#FEE2E2") : emAlerta ? Color.FromArgb("#FFEDD5") : Color.FromArgb("#DCFCE7"),
                    CorTextoBadge = vencido ? Color.FromArgb("#DC2626") : emAlerta ? Color.FromArgb("#C2410C") : Color.FromArgb("#15803D"),
                    ModelOriginal = p
                });
            }

            // 4. HISTÓRICO DE SERVIÇOS REALIZADOS (COM PAGINAÇÃO)
            _todosHistoricos = new List<HistoricoManutencaoItem>();
            foreach (var h in historicos.OrderByDescending(x => x.DataRealizada))
            {
                mapaVeiculos.TryGetValue(h.VeiculoId ?? string.Empty, out var veic);
                var placa = veic?.Placa?.ToUpperInvariant() ?? "N/A";
                var ehCorretiva = string.Equals(h.TipoManutencao, "CORRETIVA", StringComparison.OrdinalIgnoreCase);

                _todosHistoricos.Add(new HistoricoManutencaoItem
                {
                    Id = h.Id,
                    Descricao = string.IsNullOrWhiteSpace(h.DescricaoServico) ? h.TipoManutencao : h.DescricaoServico,
                    Subtitulo = $"{placa} • {h.KmRealizado.ToString("N0", Pt)} KM • {h.DataRealizada:dd/MM/yyyy}",
                    Oficina = string.IsNullOrWhiteSpace(h.OficinaFornecedor) ? "Oficina não informada" : h.OficinaFornecedor,
                    TipoBadge = ehCorretiva ? "CORRETIVA" : "PREVENTIVA",
                    CorFundoTipo = ehCorretiva ? Color.FromArgb("#FEE2E2") : Color.FromArgb("#E0F2FE"),
                    CorTextoTipo = ehCorretiva ? Color.FromArgb("#DC2626") : Color.FromArgb("#2C63B1"),
                    CustoTexto = h.CustoTotal.ToString("C2", Pt),
                    ModelOriginal = h
                });
            }

            _exibidosHistorico = TamanhoPaginaHistorico;
            AtualizarListaHistoricosPaginada();
        
    }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível carregar os dados da frota: {ex.Message}");
}
        finally
        {
            Carregando = false;
        }
    }

    // ==============================================================
    // FILTROS E PAGINAÇÃO
    // ==============================================================

    private void AplicarFiltroVeiculos()
    {
        var termo = (BuscaVeiculo ?? string.Empty).Trim();
        var statusFiltro = FiltroStatusVeiculo ?? "Todos";
        var vendoInativos = string.Equals(statusFiltro, "Inativos", StringComparison.OrdinalIgnoreCase);

        var filtrados = _todosVeiculos.Where(v =>
            (vendoInativos
                ? v.EhInativo
                : v.EhAtivo && (statusFiltro == "Todos" || string.Equals(v.Status, statusFiltro, StringComparison.OrdinalIgnoreCase))) &&
            (string.IsNullOrEmpty(termo) ||
             v.Placa.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
             v.MarcaModelo.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
             v.MotoristaNome.Contains(termo, StringComparison.OrdinalIgnoreCase)));

        Veiculos.Clear();
        foreach (var item in filtrados)
            Veiculos.Add(item);
    }

    private void AplicarFiltroRotas()
    {
        var termo = (BuscaRota ?? string.Empty).Trim();
        var filtradas = _todasRotas.Where(r =>
            string.IsNullOrEmpty(termo) ||
            r.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
            r.Trajeto.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
            r.EnderecoOrigemTexto.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
            r.EnderecoDestinoTexto.Contains(termo, StringComparison.OrdinalIgnoreCase));

        Rotas.Clear();
        foreach (var item in filtradas)
            Rotas.Add(item);
    }

    [RelayCommand]
    private void CarregarMaisHistoricos()
    {
        _exibidosHistorico += TamanhoPaginaHistorico;
        AtualizarListaHistoricosPaginada();
    }

    private void AtualizarListaHistoricosPaginada()
    {
        Historicos.Clear();
        foreach (var item in _todosHistoricos.Take(_exibidosHistorico))
            Historicos.Add(item);

        TemMaisHistoricos = _todosHistoricos.Count > Historicos.Count;
    }

    // ==============================================================
    // COMANDOS DE VEÍCULOS (INSPECIONAR / EDITAR / EXCLUIR)
    // ==============================================================

    [RelayCommand]
    private async Task InspecionarVeiculoAsync(VeiculoItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(NovoVeiculoPage)}?VeiculoId={item.Id}&Modo=inspecionar");
    }

    [RelayCommand]
    private async Task EditarVeiculoAsync(VeiculoItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(NovoVeiculoPage)}?VeiculoId={item.Id}&Modo=editar");
    }

    [RelayCommand]
    private async Task ExcluirVeiculoAsync(VeiculoItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para inativar veículos.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Confirmar Inativação",
            $"Deseja inativar o veículo {item.Placa} ({item.MarcaModelo})? O histórico de viagens e manutenções será preservado.",
            "Inativar",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            item.ModelOriginal.Ativo = false;
            item.ModelOriginal.Status = "Inativo";

            await _supabaseClient.From<Veiculo>().Update(item.ModelOriginal);
            await _db.SaveAsync(item.ModelOriginal);

            _todosVeiculos.Remove(item);
            Veiculos.Remove(item);
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível inativar o veículo: {ex.Message}");
        }
    }

    // ==============================================================
    // COMANDOS DE ROTAS
    // ==============================================================

    [RelayCommand]
    private async Task InspecionarRotaAsync(RotaItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(NovaRotaPage)}?RotaId={item.Id}&Modo=inspecionar");
    }

    [RelayCommand]
    private async Task EditarRotaAsync(RotaItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(NovaRotaPage)}?RotaId={item.Id}&Modo=editar");
    }

    [RelayCommand]
    private async Task ExcluirRotaAsync(RotaItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir rotas.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Confirmar Exclusão",
            $"Deseja excluir a rota {item.Trajeto}?",
            "Excluir",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            await _supabaseClient.From<Rota>().Delete(item.ModelOriginal);
            await _db.DeleteAsync(item.ModelOriginal);

            _todasRotas.Remove(item);
            Rotas.Remove(item);
        }
        catch (Exception ex)
        {
            await ExibirAlerta(
                "Não foi possível excluir",
                $"Se esta rota já possui viagens vinculadas, desative-a no switch em vez de excluir. Detalhe: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task AlternarStatusRotaAsync(RotaItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para alterar o status da rota.");
            return;
        }

        try
        {
            item.ModelOriginal.Ativo = item.Ativa;
            await _supabaseClient.From<Rota>().Update(item.ModelOriginal);
            await _db.SaveAsync(item.ModelOriginal);
        }
        catch (Exception ex)
        {
            item.Ativa = !item.Ativa;
            await ExibirAlerta("Erro", $"Falha ao atualizar rota: {ex.Message}");
        }
    }

    // ==============================================================
    // COMANDOS DE PLANOS PREVENTIVOS E HISTÓRICO
    // ==============================================================

    [RelayCommand]
    private async Task InspecionarPlanoAsync(PlanoManutencaoItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(ManutencaoPlanoKmPage)}?ItemId={item.Id}&TipoCadastro=plano&Modo=inspecionar");
    }

    [RelayCommand]
    private async Task EditarPlanoAsync(PlanoManutencaoItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(ManutencaoPlanoKmPage)}?ItemId={item.Id}&TipoCadastro=plano&Modo=editar");
    }

    [RelayCommand]
    private async Task ExcluirPlanoAsync(PlanoManutencaoItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir planos.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Confirmar Exclusão",
            $"Deseja excluir o plano \"{item.Titulo}\"?",
            "Excluir",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            await _supabaseClient.From<PlanoManutencao>().Delete(item.ModelOriginal);
            await _db.DeleteAsync(item.ModelOriginal);
            Planos.Remove(item);
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível excluir o plano: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task InspecionarHistoricoAsync(HistoricoManutencaoItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(ManutencaoPlanoKmPage)}?ItemId={item.Id}&TipoCadastro=servico&Modo=inspecionar");
    }

    [RelayCommand]
    private async Task EditarHistoricoAsync(HistoricoManutencaoItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(ManutencaoPlanoKmPage)}?ItemId={item.Id}&TipoCadastro=servico&Modo=editar");
    }

    [RelayCommand]
    private async Task ExcluirHistoricoAsync(HistoricoManutencaoItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir serviços.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Confirmar Exclusão",
            $"Deseja excluir o serviço \"{item.Descricao}\"?",
            "Excluir",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            var movVinculada = (await _db.GetAllAsync<Movimentacao>())
                .FirstOrDefault(m => (m.Ativo ?? true) && m.HistoricoManutencaoId == item.Id);

            if (movVinculada != null)
            {
                movVinculada.Ativo = false;
                movVinculada.HistoricoManutencaoId = null;
                await _supabaseClient.From<Movimentacao>().Update(movVinculada);
                await _db.SaveAsync(movVinculada);
            }

            await _supabaseClient.From<HistoricoManutencao>().Delete(item.ModelOriginal);
            await _db.DeleteAsync(item.ModelOriginal);

            _todosHistoricos.Remove(item);
            AtualizarListaHistoricosPaginada();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível excluir o serviço: {ex.Message}");
        }
    }

    private static async Task ExibirAlerta(string titulo, string mensagem)
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina != null)
            await pagina.DisplayAlertAsync(titulo, mensagem, "OK");
    }

    [RelayCommand]
    private async Task RegistrarExecucaoPlanoAsync(PlanoManutencaoItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync(
            $"{nameof(ManutencaoPlanoKmPage)}?TipoCadastro=servico&Modo=criar&VeiculoId={item.ModelOriginal.VeiculoId}&PlanoId={item.Id}");
    }

    [RelayCommand]
    private async Task ReativarVeiculoAsync(VeiculoItem? item)
    {
        if (item == null) return;
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para reativar veículos.");
            return;
        }

        try
        {
            item.ModelOriginal.Ativo = true;
            item.ModelOriginal.Status = "Disponível";

            await _supabaseClient.From<Veiculo>().Update(item.ModelOriginal);
            await _db.SaveAsync(item.ModelOriginal);
            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível reativar: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ExcluirDefinitivoVeiculoAsync(VeiculoItem? item)
    {
        if (item == null) return;
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir definitivamente.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Exclusão Permanente",
            $"ATENÇÃO: Deseja apagar DEFINITIVAMENTE o veículo {item.Placa}? Esta ação não pode ser desfeita.",
            "Apagar de vez",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            await _supabaseClient.From<Veiculo>().Delete(item.ModelOriginal);
            await _db.DeleteAsync(item.ModelOriginal);
            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Bloqueado pelo histórico", $"Este veículo ainda possui viagens ou manutenções vinculadas no banco e não pode ser apagado fisicamente. Detalhe: {ex.Message}");
        }
    }
}