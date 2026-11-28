using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;
using Microsoft.Maui.Storage;

namespace InovaLog.ViewModels;

internal class ViaCepResposta
{
    [JsonPropertyName("logradouro")] public string? Logradouro { get; set; }
    [JsonPropertyName("bairro")] public string? Bairro { get; set; }
    [JsonPropertyName("localidade")] public string? Localidade { get; set; }
    [JsonPropertyName("uf")] public string? Uf { get; set; }
    [JsonPropertyName("erro")] public bool? Erro { get; set; }
}

internal class IbgeMunicipioDto
{
    [JsonPropertyName("nome")] public string? Nome { get; set; }
    [JsonPropertyName("microrregiao")] public IbgeMicrorregiaoDto? Microrregiao { get; set; }
}

internal class IbgeMicrorregiaoDto
{
    [JsonPropertyName("mesorregiao")] public IbgeMesorregiaoDto? Mesorregiao { get; set; }
}

internal class IbgeMesorregiaoDto
{
    [JsonPropertyName("UF")] public IbgeUfDto? Uf { get; set; }
}

internal class IbgeUfDto
{
    [JsonPropertyName("sigla")] public string? Sigla { get; set; }
}

[QueryProperty(nameof(RotaId), "RotaId")]
[QueryProperty(nameof(Modo), "Modo")]
public partial class NovaRotaViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly string CacheCidadesPath = Path.Combine(FileSystem.AppDataDirectory, "ibge_municipios_cache.json");
    private static List<string>? _cidadesCacheMemoria;

    private readonly Supabase.Client _supabaseClient;
    private readonly DatabaseService _db;
    private Rota? _rotaEmEdicao;

    private bool _ignorarFiltroOrigem;
    private bool _ignorarFiltroDestino;

    public ObservableCollection<string> SugestoesOrigem { get; } = new();
    public ObservableCollection<string> SugestoesDestino { get; } = new();

    [ObservableProperty] private string? rotaId;
    [ObservableProperty] private string modo = "criar";

    // 0 = Apenas Cidades | 1 = Com CEP e Endereço
    [ObservableProperty] private int tipoRotaIndex = 0;

    [ObservableProperty] private string nomeRota = string.Empty;
    [ObservableProperty] private string observacoes = string.Empty;

    [ObservableProperty] private string cidadeOrigem = string.Empty;
    [ObservableProperty] private string cepOrigem = string.Empty;
    [ObservableProperty] private string enderecoOrigem = string.Empty;
    [ObservableProperty] private bool mostrarSugestoesOrigem;

    [ObservableProperty] private string cidadeDestino = string.Empty;
    [ObservableProperty] private string cepDestino = string.Empty;
    [ObservableProperty] private string enderecoDestino = string.Empty;
    [ObservableProperty] private bool mostrarSugestoesDestino;

    [ObservableProperty] private string distanciaTexto = string.Empty;
    [ObservableProperty] private bool carregandoCidades;
    [ObservableProperty] private bool buscandoCep;
    [ObservableProperty] private bool estaSalvando;

    public bool EhCriacao => string.Equals(Modo, "criar", StringComparison.OrdinalIgnoreCase);
    public bool EhInspecao => string.Equals(Modo, "inspecionar", StringComparison.OrdinalIgnoreCase);
    public bool PodeEditar => !EhInspecao;
    public bool MostrarBotaoSalvar => !EhInspecao;
    public bool PodeSalvar => !EstaSalvando && !EhInspecao;
    public bool EhModoEndereco => TipoRotaIndex == 1;

    public string TituloPagina => Modo?.ToLowerInvariant() switch
    {
        "editar" => "Editar Rota",
        "inspecionar" => "Inspecionar Rota",
        _ => "Nova Rota"
    };

    public string SubtituloPagina => Modo?.ToLowerInvariant() switch
    {
        "editar" => "Atualize os dados do trecho, endereços ou observações.",
        "inspecionar" => "Visualização completa do cadastro da rota.",
        _ => "Defina o nome, tipo de rota, origem, destino e distância."
    };

    public string TextoBotaoSalvar => EhCriacao ? "SALVAR" : "ATUALIZAR";
    public string TextoBotaoCancelar => EhInspecao ? "FECHAR" : "CANCELAR";

    public NovaRotaViewModel(Supabase.Client supabaseClient, DatabaseService db)
    {
        _supabaseClient = supabaseClient;
        _db = db;
    }

    partial void OnEstaSalvandoChanged(bool value) => OnPropertyChanged(nameof(PodeSalvar));

    partial void OnTipoRotaIndexChanged(int value)
    {
        OnPropertyChanged(nameof(EhModoEndereco));
        MostrarSugestoesOrigem = false;
        MostrarSugestoesDestino = false;
    }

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

    partial void OnCidadeOrigemChanged(string value)
    {
        if (_ignorarFiltroOrigem || EhInspecao) return;
        FiltrarCidades(value, SugestoesOrigem, v => MostrarSugestoesOrigem = v);
    }

    partial void OnCidadeDestinoChanged(string value)
    {
        if (_ignorarFiltroDestino || EhInspecao) return;
        FiltrarCidades(value, SugestoesDestino, v => MostrarSugestoesDestino = v);
    }

    public async Task InicializarAsync()
    {
        await GarantirCidadesIbgeAsync();

        if (string.IsNullOrWhiteSpace(RotaId)) return;

        _rotaEmEdicao = await _db.GetByIdAsync<Rota>(RotaId);
        if (_rotaEmEdicao == null) return;

        TipoRotaIndex = string.Equals(_rotaEmEdicao.TipoRota, "ENDERECO", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        NomeRota = _rotaEmEdicao.Nome ?? string.Empty;
        Observacoes = _rotaEmEdicao.Observacoes ?? string.Empty;

        DefinirCidadeOrigemSemFiltrar(_rotaEmEdicao.CidadeOrigem ?? string.Empty);
        CepOrigem = _rotaEmEdicao.CepOrigem ?? string.Empty;
        EnderecoOrigem = _rotaEmEdicao.EnderecoOrigem ?? string.Empty;

        DefinirCidadeDestinoSemFiltrar(_rotaEmEdicao.CidadeDestino ?? string.Empty);
        CepDestino = _rotaEmEdicao.CepDestino ?? string.Empty;
        EnderecoDestino = _rotaEmEdicao.EnderecoDestino ?? string.Empty;

        DistanciaTexto = _rotaEmEdicao.DistanciaEstimadaKm.ToString("0.##", Pt);
    }

    // ==============================================================
    // IBGE: CARREGAMENTO COM CACHE LOCAL + AUTOCOMPLETE
    // ==============================================================

    private async Task GarantirCidadesIbgeAsync()
    {
        if (_cidadesCacheMemoria != null && _cidadesCacheMemoria.Count > 0)
            return;

        CarregandoCidades = true;
        try
        {
            if (File.Exists(CacheCidadesPath))
            {
                var jsonLocal = await File.ReadAllTextAsync(CacheCidadesPath);
                var listaLocal = JsonSerializer.Deserialize<List<string>>(jsonLocal);
                if (listaLocal != null && listaLocal.Count > 0)
                {
                    _cidadesCacheMemoria = listaLocal;
                    return;
                }
            }

            if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet)
            {
                var municipios = await Http.GetFromJsonAsync<List<IbgeMunicipioDto>>(
                    "https://servicodados.ibge.gov.br/api/v1/localidades/municipios?orderBy=nome");

                if (municipios != null && municipios.Count > 0)
                {
                    _cidadesCacheMemoria = municipios
                        .Where(m => !string.IsNullOrWhiteSpace(m.Nome) && !string.IsNullOrWhiteSpace(m.Microrregiao?.Mesorregiao?.Uf?.Sigla))
                        .Select(m => $"{m.Nome} - {m.Microrregiao!.Mesorregiao!.Uf!.Sigla}")
                        .Distinct()
                        .ToList();

                    var json = JsonSerializer.Serialize(_cidadesCacheMemoria);
                    await File.WriteAllTextAsync(CacheCidadesPath, json);
                }
            }
        }
        catch
        {
            // Se falhar o download, o usuário ainda consegue operar no modo endereço ou tentar novamente
        }
        finally
        {
            CarregandoCidades = false;
        }
    }

    private void FiltrarCidades(string? termo, ObservableCollection<string> destino, Action<bool> setVisivel)
    {
        destino.Clear();

        var limpo = (termo ?? string.Empty).Trim();
        if (limpo.Length < 2 || _cidadesCacheMemoria == null || _cidadesCacheMemoria.Count == 0)
        {
            setVisivel(false);
            return;
        }

        var termoNorm = Normalizar(limpo);
        var encontradas = _cidadesCacheMemoria
            .Where(c => Normalizar(c).Contains(termoNorm))
            .Take(5);

        foreach (var cidade in encontradas)
            destino.Add(cidade);

        setVisivel(destino.Count > 0);
    }

    [RelayCommand]
    private void SelecionarCidadeOrigem(string? cidade)
    {
        if (string.IsNullOrWhiteSpace(cidade)) return;
        DefinirCidadeOrigemSemFiltrar(cidade);
        MostrarSugestoesOrigem = false;
    }

    [RelayCommand]
    private void SelecionarCidadeDestino(string? cidade)
    {
        if (string.IsNullOrWhiteSpace(cidade)) return;
        DefinirCidadeDestinoSemFiltrar(cidade);
        MostrarSugestoesDestino = false;
    }

    private void DefinirCidadeOrigemSemFiltrar(string valor)
    {
        _ignorarFiltroOrigem = true;
        CidadeOrigem = valor;
        _ignorarFiltroOrigem = false;
    }

    private void DefinirCidadeDestinoSemFiltrar(string valor)
    {
        _ignorarFiltroDestino = true;
        CidadeDestino = valor;
        _ignorarFiltroDestino = false;
    }

    // ==============================================================
    // VIACEP
    // ==============================================================

    [RelayCommand]
    private async Task BuscarCepOrigemAsync() => await BuscarViaCepAsync(CepOrigem, ehOrigem: true);

    [RelayCommand]
    private async Task BuscarCepDestinoAsync() => await BuscarViaCepAsync(CepDestino, ehOrigem: false);

    private async Task BuscarViaCepAsync(string? cepInformado, bool ehOrigem)
    {
        if (BuscandoCep) return;

        var cepLimpo = new string((cepInformado ?? string.Empty).Where(char.IsDigit).ToArray());
        if (cepLimpo.Length != 8)
        {
            await ExibirAlerta("CEP inválido", "Digite os 8 números do CEP para buscar.");
            return;
        }

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para consultar o CEP.");
            return;
        }

        BuscandoCep = true;
        try
        {
            var resp = await Http.GetFromJsonAsync<ViaCepResposta>($"https://viacep.com.br/ws/{cepLimpo}/json/");
            if (resp == null || resp.Erro == true)
            {
                await ExibirAlerta("CEP não encontrado", "Verifique o número digitado ou preencha manualmente.");
                return;
            }

            var cidadeUf = $"{resp.Localidade} - {resp.Uf}".Trim(' ', '-');
            var endereco = string.Join(", ", new[] { resp.Logradouro, resp.Bairro }.Where(s => !string.IsNullOrWhiteSpace(s)));
            var cepFormatado = $"{cepLimpo[..5]}-{cepLimpo[5..]}";

            if (ehOrigem)
            {
                CepOrigem = cepFormatado;
                DefinirCidadeOrigemSemFiltrar(cidadeUf);
                MostrarSugestoesOrigem = false;
                if (!string.IsNullOrWhiteSpace(endereco)) EnderecoOrigem = endereco;
            }
            else
            {
                CepDestino = cepFormatado;
                DefinirCidadeDestinoSemFiltrar(cidadeUf);
                MostrarSugestoesDestino = false;
                if (!string.IsNullOrWhiteSpace(endereco)) EnderecoDestino = endereco;
            }
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro na consulta", $"Não foi possível consultar o ViaCEP: {ex.Message}");
        }
        finally
        {
            BuscandoCep = false;
        }
    }

    // ==============================================================
    // SALVAR
    // ==============================================================

    [RelayCommand]
    private async Task SalvarAsync()
    {
        if (EstaSalvando || EhInspecao) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para salvar rotas.");
            return;
        }

        if (string.IsNullOrWhiteSpace(NomeRota))
        {
            await ExibirAlerta("Campo obrigatório", "Informe um nome para identificar a rota.");
            return;
        }

        if (string.IsNullOrWhiteSpace(CidadeOrigem) || string.IsNullOrWhiteSpace(CidadeDestino))
        {
            await ExibirAlerta("Campos obrigatórios", "Informe a cidade de origem e a cidade de destino.");
            return;
        }

        // No modo Cidades, valida se origem e destino existem na lista oficial do IBGE
        if (!EhModoEndereco && _cidadesCacheMemoria != null && _cidadesCacheMemoria.Count > 0)
        {
            bool origemValida = _cidadesCacheMemoria.Any(c => string.Equals(c, CidadeOrigem.Trim(), StringComparison.OrdinalIgnoreCase));
            bool destinoValido = _cidadesCacheMemoria.Any(c => string.Equals(c, CidadeDestino.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!origemValida || !destinoValido)
            {
                await ExibirAlerta("Cidade inválida", "Selecione a cidade de origem e a cidade de destino diretamente nas sugestões da lista.");
                return;
            }
        }

        if (EhModoEndereco && (string.IsNullOrWhiteSpace(EnderecoOrigem) || string.IsNullOrWhiteSpace(EnderecoDestino)))
        {
            await ExibirAlerta("Endereços obrigatórios", "No modo Endereço, preencha o endereço de origem e o de destino.");
            return;
        }

        if (!TryParseDecimal(DistanciaTexto, out var distancia) || distancia <= 0)
        {
            await ExibirAlerta("Distância inválida", "Informe uma distância estimada maior que zero (em KM).");
            return;
        }

        EstaSalvando = true;
        try
        {
            var tipo = EhModoEndereco ? "ENDERECO" : "CIDADE";
            var obsLimpa = string.IsNullOrWhiteSpace(Observacoes) ? null : Observacoes.Trim();

            if (EhCriacao)
            {
                var nova = new Rota
                {
                    Id = Guid.NewGuid().ToString(),
                    Nome = NomeRota.Trim(),
                    Observacoes = obsLimpa,
                    TipoRota = tipo,
                    CidadeOrigem = CidadeOrigem.Trim(),
                    CepOrigem = EhModoEndereco ? CepOrigem?.Trim() : null,
                    EnderecoOrigem = EhModoEndereco ? EnderecoOrigem?.Trim() : null,
                    CidadeDestino = CidadeDestino.Trim(),
                    CepDestino = EhModoEndereco ? CepDestino?.Trim() : null,
                    EnderecoDestino = EhModoEndereco ? EnderecoDestino?.Trim() : null,
                    DistanciaEstimadaKm = distancia,
                    Ativo = true,
                    CriadoEm = DateTime.UtcNow,
                    Sincronizado = true,
                    PrecisaAtualizar = false
                };

                var resp = await _supabaseClient.From<Rota>().Insert(nova);
                await _db.SaveAsync(resp.Models.FirstOrDefault() ?? nova);

                await ExibirAlerta("Sucesso", "Rota cadastrada com sucesso!");
            }
            else if (_rotaEmEdicao != null)
            {
                _rotaEmEdicao.Nome = NomeRota.Trim();
                _rotaEmEdicao.Observacoes = obsLimpa;
                _rotaEmEdicao.TipoRota = tipo;
                _rotaEmEdicao.CidadeOrigem = CidadeOrigem.Trim();
                _rotaEmEdicao.CepOrigem = EhModoEndereco ? CepOrigem?.Trim() : null;
                _rotaEmEdicao.EnderecoOrigem = EhModoEndereco ? EnderecoOrigem?.Trim() : null;
                _rotaEmEdicao.CidadeDestino = CidadeDestino.Trim();
                _rotaEmEdicao.CepDestino = EhModoEndereco ? CepDestino?.Trim() : null;
                _rotaEmEdicao.EnderecoDestino = EhModoEndereco ? EnderecoDestino?.Trim() : null;
                _rotaEmEdicao.DistanciaEstimadaKm = distancia;

                await _supabaseClient.From<Rota>().Update(_rotaEmEdicao);
                await _db.SaveAsync(_rotaEmEdicao);

                await ExibirAlerta("Sucesso", "Rota atualizada com sucesso!");
            }

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro ao salvar", $"Não foi possível salvar a rota: {ex.Message}");
        }
        finally
        {
            EstaSalvando = false;
        }
    }

    [RelayCommand]
    private async Task CancelarAsync() => await Shell.Current.GoToAsync("..");

    private static string Normalizar(string texto)
    {
        var decomposto = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().ToLowerInvariant();
    }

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