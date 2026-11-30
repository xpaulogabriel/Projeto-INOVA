using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;
using static Postgrest.Constants;

namespace InovaLog.ViewModels;

public class MotoristaOpcao
{
    public string? Id { get; init; }
    public string NomeExibicao { get; init; } = string.Empty;
    public DateTime? CnhValidade { get; init; }
}

[QueryProperty(nameof(VeiculoId), "VeiculoId")]
[QueryProperty(nameof(Modo), "Modo")]
public partial class NovoVeiculoViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");

    private readonly Supabase.Client _supabaseClient;
    private readonly DatabaseService _db;
    private Veiculo? _veiculoEmEdicao;

    public ObservableCollection<MotoristaOpcao> Motoristas { get; } = new();
    public List<string> OpcoesStatus { get; } = new() { "Disponível", "Em viagem", "Manutenção" };

    [ObservableProperty] private string? veiculoId;
    [ObservableProperty] private string modo = "criar"; // "criar", "editar", "inspecionar"

    [ObservableProperty] private string placa = string.Empty;
    [ObservableProperty] private string marca = string.Empty;
    [ObservableProperty] private string modelo = string.Empty;
    [ObservableProperty] private string capacidadeTexto = string.Empty;
    [ObservableProperty] private string hodometroTexto = string.Empty;
    [ObservableProperty] private string statusSelecionado = "Disponível";
    [ObservableProperty] private MotoristaOpcao? motoristaSelecionado;
    [ObservableProperty] private string alertaCnh = string.Empty;
    [ObservableProperty] private bool estaSalvando;

    public bool EhCriacao => string.Equals(Modo, "criar", StringComparison.OrdinalIgnoreCase);
    public bool EhInspecao => string.Equals(Modo, "inspecionar", StringComparison.OrdinalIgnoreCase);
    public bool PodeEditar => !EhInspecao;
    public bool MostrarBotaoSalvar => !EhInspecao;
    public bool PodeSalvar => !EstaSalvando && !EhInspecao;
    public bool TemAlertaCnh => !string.IsNullOrWhiteSpace(AlertaCnh);

    public string TituloPagina => Modo?.ToLowerInvariant() switch
    {
        "editar" => "Editar Veículo",
        "inspecionar" => "Inspecionar Veículo",
        _ => "Novo Veículo"
    };

    public string SubtituloPagina => Modo?.ToLowerInvariant() switch
    {
        "editar" => "Atualize os dados do veículo e o motorista titular.",
        "inspecionar" => "Visualização completa do cadastro do veículo.",
        _ => "Preencha os dados para cadastrar o veículo."
    };

    public string TextoBotaoSalvar => EhCriacao ? "SALVAR" : "ATUALIZAR";
    public string TextoBotaoCancelar => EhInspecao ? "FECHAR" : "CANCELAR";

    public NovoVeiculoViewModel(Supabase.Client supabaseClient, DatabaseService db)
    {
        _supabaseClient = supabaseClient;
        _db = db;
    }

    partial void OnEstaSalvandoChanged(bool value) => OnPropertyChanged(nameof(PodeSalvar));
    partial void OnAlertaCnhChanged(string value) => OnPropertyChanged(nameof(TemAlertaCnh));

    partial void OnModoChanged(string value)
    {
        OnPropertyChanged(nameof(EhCriacao));
        OnPropertyChanged(nameof(EhInspecao));
        OnPropertyChanged(nameof(PodeEditar));
        OnPropertyChanged(nameof(MostrarBotaoSalvar));
        OnPropertyChanged(nameof(PodeSalvar));
        OnPropertyChanged(nameof(TituloPagina));
        OnPropertyChanged(nameof(SubtituloPagina));
        OnPropertyChanged(nameof(TextoBotaoSalvar));
        OnPropertyChanged(nameof(TextoBotaoCancelar));
    }

    partial void OnMotoristaSelecionadoChanged(MotoristaOpcao? value)
    {
        if (value?.CnhValidade == null)
        {
            AlertaCnh = string.Empty;
            return;
        }

        var dias = (value.CnhValidade.Value.Date - DateTime.Today).Days;
        if (dias < 0)
            AlertaCnh = $"Atenção: CNH vencida há {Math.Abs(dias)} dia(s) ({value.CnhValidade.Value:dd/MM/yyyy}).";
        else if (dias <= 30)
            AlertaCnh = $"Aviso: CNH vence em {dias} dia(s) ({value.CnhValidade.Value:dd/MM/yyyy}).";
        else
            AlertaCnh = string.Empty;
    }

    public async Task InicializarAsync()
    {
        // Carrega motoristas (com nome vindo de usuarios)
        if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet)
        {
            var respUsuarios = await _supabaseClient.From<Usuario>().Get();
            var respMotoristas = await _supabaseClient.From<Motorista>().Get();
            await _db.ReplaceAllSyncedAsync(respUsuarios.Models);
            await _db.ReplaceAllSyncedAsync(respMotoristas.Models);
        }

        var usuarios = (await _db.GetAllAsync<Usuario>()).ToDictionary(u => u.Id, u => u);
        var motoristas = await _db.GetAllAsync<Motorista>();

        Motoristas.Clear();
        Motoristas.Add(new MotoristaOpcao { Id = null, NomeExibicao = "Nenhum motorista vinculado" });

        foreach (var m in motoristas)
        {
            usuarios.TryGetValue(m.UsuarioId, out var u);
            if (u != null && u.Ativo == false) continue;

            var nome = u?.Nome ?? "Motorista";
            var cnh = string.IsNullOrWhiteSpace(m.CnhCategoria) ? "" : $" (Cat {m.CnhCategoria})";

            Motoristas.Add(new MotoristaOpcao
            {
                Id = m.Id,
                NomeExibicao = $"{nome}{cnh}",
                CnhValidade = m.CnhValidade
            });
        }

        if (!string.IsNullOrWhiteSpace(VeiculoId))
        {
            await CarregarVeiculoExistenteAsync(VeiculoId);
        }
        else if (MotoristaSelecionado == null)
        {
            MotoristaSelecionado = Motoristas.FirstOrDefault();
        }
    }

    private async Task CarregarVeiculoExistenteAsync(string id)
    {
        _veiculoEmEdicao = await _db.GetByIdAsync<Veiculo>(id);
        if (_veiculoEmEdicao == null) return;

        Placa = _veiculoEmEdicao.Placa ?? string.Empty;
        Marca = _veiculoEmEdicao.Marca ?? string.Empty;
        Modelo = _veiculoEmEdicao.Modelo ?? string.Empty;
        CapacidadeTexto = _veiculoEmEdicao.CapacidadeCarga.ToString("0.##", Pt);
        HodometroTexto = (_veiculoEmEdicao.KmAcumulado ?? 0m).ToString("0.##", Pt);
        StatusSelecionado = string.IsNullOrWhiteSpace(_veiculoEmEdicao.Status) ? "Disponível" : _veiculoEmEdicao.Status;

        MotoristaSelecionado = Motoristas.FirstOrDefault(m => m.Id == _veiculoEmEdicao.MotoristaResponsavelId)
                               ?? Motoristas.FirstOrDefault();
    }

    [RelayCommand]
    private async Task SalvarAsync()
    {
        if (EstaSalvando || EhInspecao) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para salvar veículos.");
            return;
        }

        var placaLimpa = NormalizarPlaca(Placa);
        if (string.IsNullOrWhiteSpace(placaLimpa) ||
            string.IsNullOrWhiteSpace(Marca) ||
            string.IsNullOrWhiteSpace(Modelo))
        {
            await ExibirAlerta("Campos obrigatórios", "Preencha Placa, Marca e Modelo.");
            return;
        }

        if (!PlacaEhValida(placaLimpa))
        {
            await ExibirAlerta("Placa inválida", "Informe uma placa válida no padrão Mercosul (ABC1D23) ou Antigo (ABC-1234).");
            return;
        }

        if (!TryParseDecimal(CapacidadeTexto, out var capacidade) || capacidade <= 0)
        {
            await ExibirAlerta("Capacidade inválida", "Informe uma capacidade de carga válida (em toneladas).");
            return;
        }

        if (!TryParseDecimal(HodometroTexto, out var hodometro) || hodometro < 0)
        {
            await ExibirAlerta("Hodômetro inválido", "Informe um valor de hodômetro válido (em KM).");
            return;
        }

        EstaSalvando = true;
        try
        {
            // Verifica duplicidade no Supabase (criação e edição)
            var existente = await _supabaseClient
                .From<Veiculo>()
                .Filter("placa", Operator.ILike, placaLimpa)
                .Get();

            var idAtual = _veiculoEmEdicao?.Id;
            if (existente.Models.Any(v => v.Id != idAtual))
            {
                await ExibirAlerta("Placa já cadastrada", $"Já existe um veículo cadastrado com a placa {placaLimpa}.");
                return;
            }

            if (EhCriacao)
            {
                var novo = new Veiculo
                {
                    Id = Guid.NewGuid().ToString(),
                    Placa = placaLimpa,
                    Marca = Marca.Trim(),
                    Modelo = Modelo.Trim(),
                    CapacidadeCarga = capacidade,
                    KmAcumulado = hodometro,
                    Status = string.IsNullOrWhiteSpace(StatusSelecionado) ? "Disponível" : StatusSelecionado,
                    MotoristaResponsavelId = MotoristaSelecionado?.Id,
                    Ativo = true,
                    CriadoEm = DateTime.UtcNow,
                    Sincronizado = true,
                    PrecisaAtualizar = false
                };

                var resp = await _supabaseClient.From<Veiculo>().Insert(novo);
                await _db.SaveAsync(resp.Models.FirstOrDefault() ?? novo);

                await ExibirAlerta("Sucesso", $"Veículo {placaLimpa} cadastrado!");
            }
            else if (_veiculoEmEdicao != null)
            {
                _veiculoEmEdicao.Placa = placaLimpa;
                _veiculoEmEdicao.Marca = Marca.Trim();
                _veiculoEmEdicao.Modelo = Modelo.Trim();
                _veiculoEmEdicao.CapacidadeCarga = capacidade;
                _veiculoEmEdicao.KmAcumulado = hodometro;
                _veiculoEmEdicao.Status = string.IsNullOrWhiteSpace(StatusSelecionado) ? "Disponível" : StatusSelecionado;
                _veiculoEmEdicao.MotoristaResponsavelId = MotoristaSelecionado?.Id;

                await _supabaseClient.From<Veiculo>().Update(_veiculoEmEdicao);
                await _db.SaveAsync(_veiculoEmEdicao);

                await ExibirAlerta("Sucesso", $"Veículo {placaLimpa} atualizado!");
            }

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro ao salvar", $"Não foi possível salvar o veículo: {ex.Message}");
        }
        finally
        {
            EstaSalvando = false;
        }
    }

    [RelayCommand]
    private async Task CancelarAsync() => await Shell.Current.GoToAsync("..");

    private static string NormalizarPlaca(string? placa) =>
        (placa ?? string.Empty).Trim().Replace("-", "").Replace(" ", "").ToUpperInvariant();

    private static bool PlacaEhValida(string placaLimpa) =>
        Regex.IsMatch(placaLimpa, @"^[A-Z]{3}[0-9]{4}$") ||         // Padrão Antigo (ABC1234)
        Regex.IsMatch(placaLimpa, @"^[A-Z]{3}[0-9][A-Z][0-9]{2}$"); // Padrão Mercosul (ABC1D23)

    private static bool TryParseDecimal(string? texto, out decimal valor)
    {
        var limpo = (texto ?? string.Empty).Trim().Replace(".", "").Replace(",", ".");
        return decimal.TryParse(limpo, NumberStyles.Any, CultureInfo.InvariantCulture, out valor);
    }

    private static async Task ExibirAlerta(string titulo, string mensagem)
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina != null)
            await pagina.DisplayAlertAsync(titulo, mensagem, "OK");
    }
}