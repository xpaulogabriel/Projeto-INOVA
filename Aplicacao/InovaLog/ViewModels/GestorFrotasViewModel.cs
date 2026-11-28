using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;
using Microsoft.Maui.Graphics;

namespace InovaLog.ViewModels;

public partial class VeiculoItem : ObservableObject
{
    public string Id { get; init; } = string.Empty;
    public string Placa { get; init; } = string.Empty;
    public string MarcaModelo { get; init; } = string.Empty;
    public string CapacidadeTexto { get; init; } = string.Empty;
    public string HodometroTexto { get; init; } = string.Empty;
    public Veiculo ModelOriginal { get; init; } = null!;

    [ObservableProperty] private string status = "Disponível";

    public Color CorFundoStatus => Status.ToLowerInvariant() switch
    {
        var s when s.Contains("viagem") || s.Contains("rota") => Color.FromArgb("#FFF7ED"),
        var s when s.Contains("manut") => Color.FromArgb("#FEE2E2"),
        _ => Color.FromArgb("#F0FDF4")
    };

    public Color CorTextoStatus => Status.ToLowerInvariant() switch
    {
        var s when s.Contains("viagem") || s.Contains("rota") => Color.FromArgb("#F59E0B"),
        var s when s.Contains("manut") => Color.FromArgb("#DC2626"),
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
    public string Trajeto { get; init; } = string.Empty;
    public string DistanciaTexto { get; init; } = string.Empty;
    public Rota ModelOriginal { get; init; } = null!;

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
}

public class HistoricoManutencaoItem
{
    public string Id { get; init; } = string.Empty;
    public string Descricao { get; init; } = string.Empty;
    public string Subtitulo { get; init; } = string.Empty;
    public string CustoTexto { get; init; } = string.Empty;
}

public partial class GestorFrotasViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");

    private readonly DatabaseService _db;
    private readonly Supabase.Client _supabaseClient;

    public ObservableCollection<VeiculoItem> Veiculos { get; } = new();
    public ObservableCollection<RotaItem> Rotas { get; } = new();
    public ObservableCollection<PlanoManutencaoItem> Planos { get; } = new();
    public ObservableCollection<HistoricoManutencaoItem> Historicos { get; } = new();

    [ObservableProperty] private bool carregando;

    public GestorFrotasViewModel(DatabaseService db, Supabase.Client supabaseClient)
    {
        _db = db;
        _supabaseClient = supabaseClient;
    }

    public async Task CarregarDadosAsync()
    {
        Carregando = true;
        try
        {
            if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet)
            {
                var respVeiculos = await _supabaseClient.From<Veiculo>().Get();
                var respRotas = await _supabaseClient.From<Rota>().Get();
                var respPlanos = await _supabaseClient.From<PlanoManutencao>().Get();
                var respHistoricos = await _supabaseClient.From<HistoricoManutencao>().Get();

                await _db.ReplaceAllSyncedAsync(respVeiculos.Models);
                await _db.ReplaceAllSyncedAsync(respRotas.Models);
                await _db.ReplaceAllSyncedAsync(respPlanos.Models);
                await _db.ReplaceAllSyncedAsync(respHistoricos.Models);
            }

            var veiculos = await _db.GetAllAsync<Veiculo>();
            var rotas = await _db.GetAllAsync<Rota>();
            var planos = await _db.GetAllAsync<PlanoManutencao>();
            var historicos = await _db.GetAllAsync<HistoricoManutencao>();

            var mapaVeiculos = veiculos.ToDictionary(v => v.Id, v => v);

            // 1. VEÍCULOS
            Veiculos.Clear();
            foreach (var v in veiculos.Where(x => x.Ativo ?? true).OrderBy(x => x.Placa))
            {
                Veiculos.Add(new VeiculoItem
                {
                    Id = v.Id,
                    Placa = (v.Placa ?? string.Empty).ToUpperInvariant(),
                    MarcaModelo = $"{v.Marca} {v.Modelo}".Trim(),
                    CapacidadeTexto = $"{v.CapacidadeCarga.ToString("N0", Pt)} toneladas",
                    HodometroTexto = $"{(v.KmAcumulado ?? 0).ToString("N0", Pt)} KM",
                    Status = string.IsNullOrWhiteSpace(v.Status) ? "Disponível" : v.Status,
                    ModelOriginal = v
                });
            }

            // 2. ROTAS PADRÃO
            Rotas.Clear();
            foreach (var r in rotas.OrderBy(x => x.CidadeOrigem))
            {
                Rotas.Add(new RotaItem
                {
                    Id = r.Id,
                    Trajeto = $"{r.CidadeOrigem} → {r.CidadeDestino}",
                    DistanciaTexto = $"{r.DistanciaEstimadaKm.ToString("N0", Pt)} KM",
                    Ativa = r.Ativo ?? true,
                    ModelOriginal = r
                });
            }

            // 3. PLANOS PREVENTIVOS POR KM
            Planos.Clear();
            foreach (var p in planos.Where(x => x.Ativo ?? true))
            {
                mapaVeiculos.TryGetValue(p.VeiculoId ?? string.Empty, out var veic);
                var placa = veic?.Placa?.ToUpperInvariant() ?? "N/A";
                var kmAtual = veic?.KmAcumulado ?? 0m;
                var intervalo = p.IntervaloKm ?? 0m;

                // Calcula o próximo alvo com base na última manutenção realizada neste plano
                var ultima = historicos
                    .Where(h => h.PlanoManutencaoId == p.Id)
                    .OrderByDescending(h => h.KmRealizado)
                    .FirstOrDefault();

                var baseKm = ultima?.KmRealizado ?? 0m;
                var alvoKm = intervalo > 0 ? baseKm + intervalo : kmAtual;
                var faltam = alvoKm - kmAtual;
                var vencido = faltam <= 0;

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
                    CorFaixa = vencido ? Color.FromArgb("#DC2626") : Color.FromArgb("#B45309"),
                    CorFundoBadge = vencido ? Color.FromArgb("#FEE2E2") : Color.FromArgb("#FFEDD5"),
                    CorTextoBadge = vencido ? Color.FromArgb("#DC2626") : Color.FromArgb("#C2410C")
                });
            }

            // 4. HISTÓRICO DE SERVIÇOS REALIZADOS
            Historicos.Clear();
            foreach (var h in historicos.OrderByDescending(x => x.DataRealizada))
            {
                mapaVeiculos.TryGetValue(h.VeiculoId ?? string.Empty, out var veic);
                var placa = veic?.Placa?.ToUpperInvariant() ?? "N/A";

                Historicos.Add(new HistoricoManutencaoItem
                {
                    Id = h.Id,
                    Descricao = string.IsNullOrWhiteSpace(h.DescricaoServico) ? h.TipoManutencao : h.DescricaoServico,
                    Subtitulo = $"{placa} • {h.KmRealizado.ToString("N0", Pt)} KM • {h.DataRealizada:dd/MM/yyyy}",
                    CustoTexto = h.CustoTotal.ToString("C2", Pt)
                });
            }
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
            item.Ativa = !item.Ativa; // Reverte visualmente se falhar
            await ExibirAlerta("Erro", $"Falha ao atualizar rota: {ex.Message}");
        }
    }

    private static async Task ExibirAlerta(string titulo, string mensagem)
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina != null)
            await pagina.DisplayAlertAsync(titulo, mensagem, "OK");
    }
}