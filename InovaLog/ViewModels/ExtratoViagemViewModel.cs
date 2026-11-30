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

    [ObservableProperty] private string totalReceitaTexto = "R$ 0,00";
    [ObservableProperty] private string totalGastoTexto = "R$ 0,00";
    [ObservableProperty] private string lucroLiquidoTexto = "R$ 0,00";
    [ObservableProperty] private Color corLucro = Color.FromArgb("#15803D");

    [ObservableProperty] private string totalPagoTexto = "R$ 0,00";
    [ObservableProperty] private string totalPendenteTexto = "R$ 0,00";
    [ObservableProperty] private string consumoMedioTexto = "—";
    [ObservableProperty] private string custoPorKmTexto = "—";
    [ObservableProperty] private bool carregando;

    public bool PodeVerFinanceiro => SessaoPerfil.TemAcesso(ModuloApp.Financeiro);
    public bool EhModoMotorista => !PodeVerFinanceiro;
    public string TituloLista => PodeVerFinanceiro ? "Lançamentos da Viagem" : "Despesas da Viagem";

    public ExtratoViagemViewModel(DatabaseService db, Supabase.Client supabaseClient)
    {
        _db = db;
        _supabaseClient = supabaseClient;
    }

    public async Task CarregarAsync()
    {
        if (string.IsNullOrWhiteSpace(ViagemId)) return;

        OnPropertyChanged(nameof(PodeVerFinanceiro));
        OnPropertyChanged(nameof(EhModoMotorista));
        OnPropertyChanged(nameof(TituloLista));

        Carregando = true;
        try
        {
            if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet &&
                _supabaseClient.Auth.CurrentSession != null)
            {
                var respMovs = await _supabaseClient.From<Movimentacao>().Get();
                var respViagens = await _supabaseClient.From<Viagem>().Get();
                await _db.ReplaceAllSyncedAsync(respMovs.Models);
                await _db.ReplaceAllSyncedAsync(respViagens.Models);
            }

            var todasViagens = await _db.GetAllAsync<Viagem>();
            var viagem = todasViagens.FirstOrDefault(v => v.Id == ViagemId);
            if (viagem == null) return;

            // Inclui retornos vazios vinculados a esta viagem de ida
            var retornosVinculados = todasViagens
                .Where(v => v.ViagemOrigemId == ViagemId)
                .ToList();

            var idsCiclo = new HashSet<string> { ViagemId };
            foreach (var r in retornosVinculados) idsCiclo.Add(r.Id);

            var veiculo = !string.IsNullOrWhiteSpace(viagem.VeiculoId)
                ? await _db.GetByIdAsync<Veiculo>(viagem.VeiculoId)
                : null;

            var rota = !string.IsNullOrWhiteSpace(viagem.RotaId)
                ? await _db.GetByIdAsync<Rota>(viagem.RotaId)
                : null;

            var categorias = (await _db.GetAllAsync<Categoria>()).ToDictionary(c => c.Id, c => c);
            var movs = (await _db.GetAllAsync<Movimentacao>())
                .Where(m => (m.Ativo ?? true) &&
                            !string.IsNullOrWhiteSpace(m.ViagemId) &&
                            idsCiclo.Contains(m.ViagemId))
                .OrderByDescending(m => m.DataVencimento)
                .ToList();

            var cod = viagem.NumeroViagem.HasValue && viagem.NumeroViagem.Value > 0
                ? $"VG-{viagem.NumeroViagem.Value}"
                : "VG";

            var placa = veiculo?.Placa?.ToUpperInvariant() ?? "Veículo";
            var trajeto = rota != null ? $"{rota.CidadeOrigem} → {rota.CidadeDestino}" : "Rota";
            var tagRetorno = retornosVinculados.Count > 0 ? $" (+{retornosVinculados.Count} retorno)" : "";

            TituloViagem = $"Extrato {cod}";
            SubtituloViagem = $"{placa} • {trajeto}{tagRetorno}";

            bool podeVerFin = PodeVerFinanceiro;

            decimal totalReceita = 0;
            decimal totalDespesa = 0;
            decimal despesaPaga = 0;
            decimal despesaPendente = 0;

            Despesas.Clear();
            foreach (var m in movs)
            {
                categorias.TryGetValue(m.CategoriaId, out var cat);
                var ehEntrada = string.Equals(cat?.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase);

                // Omite receitas (frete) para perfis sem permissão financeira
                if (ehEntrada && !podeVerFin)
                    continue;

                var pago = string.Equals(m.Status, "PAGO", StringComparison.OrdinalIgnoreCase);
                var ehDeRetorno = m.ViagemId != ViagemId;

                if (ehEntrada)
                {
                    totalReceita += m.Valor;
                }
                else
                {
                    totalDespesa += m.Valor;
                    if (pago) despesaPaga += m.Valor;
                    else despesaPendente += m.Valor;
                }

                var litrosInfo = m.QuantidadeLitros.HasValue && m.QuantidadeLitros.Value > 0
                    ? $" • {m.QuantidadeLitros.Value.ToString("0.##", Pt)} L"
                    : string.Empty;

                var prefixoRetorno = ehDeRetorno ? "[Retorno] " : "";

                Despesas.Add(new DespesaViagemItem
                {
                    Id = m.Id,
                    Descricao = $"{prefixoRetorno}{(string.IsNullOrWhiteSpace(m.Descricao) ? (cat?.Nome ?? "Lançamento") : m.Descricao)}",
                    Subtitulo = $"{cat?.Nome ?? "Geral"} • {m.DataVencimento:dd/MM/yyyy}{litrosInfo}",
                    ValorTexto = $"{(ehEntrada ? "+" : "-")} {m.Valor.ToString("C2", Pt)}",
                    CorValor = ehEntrada ? Color.FromArgb("#10B981") : Color.FromArgb("#EF4444"),
                    StatusTexto = pago ? "PAGO" : "PENDENTE",
                    CorFundoStatus = pago ? Color.FromArgb("#DCFCE7") : Color.FromArgb("#FEF3C7"),
                    CorTextoStatus = pago ? Color.FromArgb("#15803D") : Color.FromArgb("#B45309"),
                    ModelOriginal = m
                });
            }

            var lucro = totalReceita - totalDespesa;
            TotalReceitaTexto = totalReceita.ToString("C2", Pt);
            TotalGastoTexto = totalDespesa.ToString("C2", Pt);
            LucroLiquidoTexto = lucro.ToString("C2", Pt);
            CorLucro = lucro >= 0 ? Color.FromArgb("#15803D") : Color.FromArgb("#DC2626");

            TotalPagoTexto = despesaPaga.ToString("C2", Pt);
            TotalPendenteTexto = despesaPendente.ToString("C2", Pt);

            // Indicadores automáticos (KM total do ciclo: ida + retornos)
            var kmBase = (viagem.DistanciaRealKm ?? viagem.DistanciaEstimadaKm) +
                         retornosVinculados.Sum(r => r.DistanciaRealKm ?? r.DistanciaEstimadaKm);

            var totalLitros = movs.Where(x => x.QuantidadeLitros.HasValue && x.QuantidadeLitros.Value > 0)
                                  .Sum(x => x.QuantidadeLitros!.Value);

            ConsumoMedioTexto = kmBase > 0 && totalLitros > 0
                ? $"{(kmBase / totalLitros).ToString("N2", Pt)} KM/L"
                : "Sem abastecimento";

            CustoPorKmTexto = kmBase > 0 && totalDespesa > 0
                ? $"{(totalDespesa / kmBase).ToString("C2", Pt)} / KM"
                : "—";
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
        await Shell.Current.GoToAsync($"{nameof(NovaDespesaPag)}?MovimentacaoId={item.Id}&Modo=inspecionar");
    }

    [RelayCommand]
    private async Task EditarDespesaAsync(DespesaViagemItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(NovaDespesaPag)}?MovimentacaoId={item.Id}&Modo=editar");
    }

    [RelayCommand]
    private async Task ExcluirDespesaAsync(DespesaViagemItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir lançamentos.");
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
            item.ModelOriginal.Ativo = false;
            await _supabaseClient.From<Movimentacao>().Update(item.ModelOriginal);
            await _db.SaveAsync(item.ModelOriginal);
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