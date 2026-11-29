using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;
using InovaLog.Views;
using Microsoft.Maui.Graphics;

namespace InovaLog.ViewModels;

[QueryProperty(nameof(ViagemId), "ViagemId")]
public partial class ExtratoViagemViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");

    private readonly DatabaseService _db;
    private readonly Supabase.Client _supabaseClient;

    public ObservableCollection<DespesaViagemItem> Despesas { get; } = new();

    [ObservableProperty] private string? viagemId;
    [ObservableProperty] private string tituloViagem = "Extrato da Viagem";
    [ObservableProperty] private string subtituloViagem = string.Empty;
    [ObservableProperty] private string totalGastoTexto = "R$ 0,00";
    [ObservableProperty] private string totalPagoTexto = "R$ 0,00";
    [ObservableProperty] private string totalPendenteTexto = "R$ 0,00";
    [ObservableProperty] private string consumoMedioTexto = "—";
    [ObservableProperty] private string custoPorKmTexto = "—";
    [ObservableProperty] private bool carregando;

    public ExtratoViagemViewModel(DatabaseService db, Supabase.Client supabaseClient)
    {
        _db = db;
        _supabaseClient = supabaseClient;
    }

    public async Task CarregarAsync()
    {
        if (string.IsNullOrWhiteSpace(ViagemId)) return;

        Carregando = true;
        try
        {
            if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet &&
                _supabaseClient.Auth.CurrentSession != null)
            {
                var respMovs = await _supabaseClient.From<Movimentacao>().Get();
                await _db.ReplaceAllSyncedAsync(respMovs.Models);
            }

            var viagem = await _db.GetByIdAsync<Viagem>(ViagemId);
            if (viagem == null) return;

            var veiculo = !string.IsNullOrWhiteSpace(viagem.VeiculoId)
                ? await _db.GetByIdAsync<Veiculo>(viagem.VeiculoId)
                : null;

            var rota = !string.IsNullOrWhiteSpace(viagem.RotaId)
                ? await _db.GetByIdAsync<Rota>(viagem.RotaId)
                : null;

            var categorias = (await _db.GetAllAsync<Categoria>()).ToDictionary(c => c.Id, c => c);
            var movs = (await _db.GetAllAsync<Movimentacao>())
                .Where(m => m.ViagemId == ViagemId)
                .OrderByDescending(m => m.DataVencimento)
                .ToList();

            var cod = viagem.NumeroViagem.HasValue && viagem.NumeroViagem.Value > 0
                ? $"VG-{viagem.NumeroViagem.Value}"
                : "VG";

            var placa = veiculo?.Placa?.ToUpperInvariant() ?? "Veículo";
            var trajeto = rota != null ? $"{rota.CidadeOrigem} → {rota.CidadeDestino}" : "Rota";

            TituloViagem = $"Extrato {cod}";
            SubtituloViagem = $"{placa} • {trajeto}";

            var totalGeral = movs.Sum(x => x.Valor);
            var totalPago = movs.Where(x => string.Equals(x.Status, "PAGO", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Valor);
            var totalPendente = totalGeral - totalPago;

            TotalGastoTexto = totalGeral.ToString("C2", Pt);
            TotalPagoTexto = totalPago.ToString("C2", Pt);
            TotalPendenteTexto = totalPendente.ToString("C2", Pt);

            // Indicadores automáticos (KM/L e R$/KM)
            var kmBase = viagem.DistanciaRealKm ?? viagem.DistanciaEstimadaKm;
            var totalLitros = movs.Where(x => x.QuantidadeLitros.HasValue && x.QuantidadeLitros.Value > 0)
                                  .Sum(x => x.QuantidadeLitros!.Value);

            ConsumoMedioTexto = kmBase > 0 && totalLitros > 0
                ? $"{(kmBase / totalLitros).ToString("N2", Pt)} KM/L"
                : "Sem abastecimento";

            CustoPorKmTexto = kmBase > 0 && totalGeral > 0
                ? $"{(totalGeral / kmBase).ToString("C2", Pt)} / KM"
                : "—";

            Despesas.Clear();
            foreach (var m in movs)
            {
                categorias.TryGetValue(m.CategoriaId, out var cat);
                var pago = string.Equals(m.Status, "PAGO", StringComparison.OrdinalIgnoreCase);
                var litrosInfo = m.QuantidadeLitros.HasValue && m.QuantidadeLitros.Value > 0
                    ? $" • {m.QuantidadeLitros.Value.ToString("0.##", Pt)} L"
                    : string.Empty;

                Despesas.Add(new DespesaViagemItem
                {
                    Id = m.Id,
                    Descricao = string.IsNullOrWhiteSpace(m.Descricao) ? (cat?.Nome ?? "Despesa") : m.Descricao,
                    Subtitulo = $"{cat?.Nome ?? "Geral"} • {m.DataVencimento:dd/MM/yyyy}{litrosInfo}",
                    ValorTexto = m.Valor.ToString("C2", Pt),
                    StatusTexto = pago ? "PAGO" : "PENDENTE",
                    CorFundoStatus = pago ? Color.FromArgb("#DCFCE7") : Color.FromArgb("#FEF3C7"),
                    CorTextoStatus = pago ? Color.FromArgb("#15803D") : Color.FromArgb("#B45309"),
                    ModelOriginal = m
                });
            }
        }
        finally
        {
            Carregando = false;
        }
    }

    [RelayCommand]
    private async Task AdicionarDespesaAsync()
    {
        if (string.IsNullOrWhiteSpace(ViagemId)) return;
        await Shell.Current.GoToAsync($"{nameof(GastoEstradaPage)}?ViagemId={ViagemId}");
    }

    [RelayCommand]
    private async Task InspecionarDespesaAsync(DespesaViagemItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(GastoEstradaPage)}?DespesaId={item.Id}&Modo=inspecionar");
    }

    [RelayCommand]
    private async Task EditarDespesaAsync(DespesaViagemItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(GastoEstradaPage)}?DespesaId={item.Id}&Modo=editar");
    }

    [RelayCommand]
    private async Task ExcluirDespesaAsync(DespesaViagemItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir despesas.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Confirmar Exclusão",
            $"Deseja excluir \"{item.Descricao}\" ({item.ValorTexto})?",
            "Excluir",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            await _supabaseClient.From<Movimentacao>().Delete(item.ModelOriginal);
            await _db.DeleteAsync(item.ModelOriginal);
            await CarregarAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível excluir: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task VoltarAsync() => await Shell.Current.GoToAsync("..");

    private static async Task ExibirAlerta(string titulo, string mensagem)
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina != null)
            await pagina.DisplayAlertAsync(titulo, mensagem, "OK");
    }
}