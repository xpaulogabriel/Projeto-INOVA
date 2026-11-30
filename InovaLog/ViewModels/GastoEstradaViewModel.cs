using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;
using Microsoft.Maui.Media;
using Microsoft.Maui.Storage;

namespace InovaLog.ViewModels;

public class ViagemOpcao
{
    public string? Id { get; init; }
    public string Descricao { get; init; } = string.Empty;
}

public class CategoriaOpcao
{
    public int Id { get; init; }
    public string Nome { get; init; } = string.Empty;
}

public class FormaPagamentoOpcao
{
    public int Id { get; init; }
    public string Nome { get; init; } = string.Empty;
}

[QueryProperty(nameof(ViagemIdParam), "ViagemId")]
[QueryProperty(nameof(DespesaId), "DespesaId")]
[QueryProperty(nameof(Modo), "Modo")]
public partial class GastoEstradaViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");

    private readonly Supabase.Client _supabaseClient;
    private readonly DatabaseService _db;
    private Movimentacao? _despesaEmEdicao;

    public ObservableCollection<ViagemOpcao> Viagens { get; } = new();
    public ObservableCollection<CategoriaOpcao> Categorias { get; } = new();
    public ObservableCollection<FormaPagamentoOpcao> FormasPagamento { get; } = new();

    [ObservableProperty] private string? viagemIdParam;
    [ObservableProperty] private string? despesaId;
    [ObservableProperty] private string modo = "criar";

    [ObservableProperty] private ViagemOpcao? viagemSelecionada;
    [ObservableProperty] private CategoriaOpcao? categoriaSelecionada;
    [ObservableProperty] private FormaPagamentoOpcao? formaPagamentoSelecionada;

    [ObservableProperty] private string descricao = string.Empty;
    [ObservableProperty] private string valorTexto = string.Empty;
    [ObservableProperty] private string litrosTexto = string.Empty;
    [ObservableProperty] private string precoLitroTexto = "R$ 0,00 / L";

    // 0 = Pago na hora | 1 = Faturado / Pendente
    [ObservableProperty] private int statusIndex = 0;
    [ObservableProperty] private DateTime dataDespesa = DateTime.Today;
    [ObservableProperty] private DateTime dataPagamento = DateTime.Today;

    [ObservableProperty] private string? caminhoComprovanteLocal;
    [ObservableProperty] private string nomeArquivoComprovante = "Nenhum comprovante anexado";
    [ObservableProperty] private bool estaSalvando;

    public bool EhCriacao => string.Equals(Modo, "criar", StringComparison.OrdinalIgnoreCase);
    public bool EhInspecao => string.Equals(Modo, "inspecionar", StringComparison.OrdinalIgnoreCase);
    public bool PodeEditar => !EhInspecao;
    public bool MostrarBotaoSalvar => !EhInspecao;
    public bool PodeSalvar => !EstaSalvando && !EhInspecao;

    public string TituloPagina => Modo?.ToLowerInvariant() switch
    {
        "editar" => "Editar Despesa",
        "inspecionar" => "Inspecionar Despesa",
        _ => "Despesa de Viagem"
    };

    public string TextoBotaoSalvar => EhCriacao ? "SALVAR" : "ATUALIZAR";
    public string TextoBotaoCancelar => EhInspecao ? "FECHAR" : "CANCELAR";

    public bool EhCombustivel =>
        CategoriaSelecionada != null &&
        (CategoriaSelecionada.Nome.Contains("combust", StringComparison.OrdinalIgnoreCase) ||
         CategoriaSelecionada.Nome.Contains("diesel", StringComparison.OrdinalIgnoreCase) ||
         CategoriaSelecionada.Nome.Contains("abastec", StringComparison.OrdinalIgnoreCase));

    public bool EhPago => StatusIndex == 0;
    public bool TemComprovante => !string.IsNullOrWhiteSpace(CaminhoComprovanteLocal);

    public GastoEstradaViewModel(Supabase.Client supabaseClient, DatabaseService db)
    {
        _supabaseClient = supabaseClient;
        _db = db;
    }

    partial void OnEstaSalvandoChanged(bool value) => OnPropertyChanged(nameof(PodeSalvar));
    partial void OnStatusIndexChanged(int value) => OnPropertyChanged(nameof(EhPago));
    partial void OnCaminhoComprovanteLocalChanged(string? value) => OnPropertyChanged(nameof(TemComprovante));

    partial void OnModoChanged(string value)
    {
        OnPropertyChanged(nameof(EhCriacao));
        OnPropertyChanged(nameof(EhInspecao));
        OnPropertyChanged(nameof(PodeEditar));
        OnPropertyChanged(nameof(MostrarBotaoSalvar));
        OnPropertyChanged(nameof(PodeSalvar));
        OnPropertyChanged(nameof(TituloPagina));
        OnPropertyChanged(nameof(TextoBotaoSalvar));
        OnPropertyChanged(nameof(TextoBotaoCancelar));
    }

    partial void OnCategoriaSelecionadaChanged(CategoriaOpcao? value)
    {
        OnPropertyChanged(nameof(EhCombustivel));
        if (!EhCombustivel)
        {
            LitrosTexto = string.Empty;
            PrecoLitroTexto = "R$ 0,00 / L";
        }
    }

    partial void OnValorTextoChanged(string value) => RecalcularPrecoLitro();
    partial void OnLitrosTextoChanged(string value) => RecalcularPrecoLitro();

    private void RecalcularPrecoLitro()
    {
        if (TryParseDecimal(ValorTexto, out var valor) &&
            TryParseDecimal(LitrosTexto, out var litros) &&
            valor > 0 && litros > 0)
        {
            var preco = valor / litros;
            PrecoLitroTexto = $"{preco.ToString("C2", Pt)} / L";
        }
        else
        {
            PrecoLitroTexto = "R$ 0,00 / L";
        }
    }

    public async Task InicializarAsync()
    {
        // 1. Preenche imediatamente com o cache local
        await PopularListasDoCacheAsync();

        // 2. Sincroniza em segundo plano se estiver online e logado
        try
        {
            if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet &&
                _supabaseClient.Auth.CurrentSession != null)
            {
                var respVig = await _supabaseClient.From<Viagem>().Get();
                var respRot = await _supabaseClient.From<Rota>().Get();
                var respVeic = await _supabaseClient.From<Veiculo>().Get();
                var respCat = await _supabaseClient.From<Categoria>().Get();
                var respFp = await _supabaseClient.From<FormaPagamento>().Get();

                await _db.ReplaceAllSyncedAsync(respVig.Models);
                if (respRot.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respRot.Models);
                if (respVeic.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respVeic.Models);
                if (respCat.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respCat.Models);
                if (respFp.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respFp.Models);

                await PopularListasDoCacheAsync();
            }
        }
        catch
        {
            // Mantém os dados locais caso falhe a rede
        }
    }

    private async Task PopularListasDoCacheAsync()
    {
        var viagens = await _db.GetAllAsync<Viagem>();
        if (!SessaoPerfil.TemAcesso(ModuloApp.Frota) && !SessaoPerfil.TemAcesso(ModuloApp.Financeiro))
        {
            var usuarios = await _db.GetAllAsync<Usuario>();
            var motoristas = await _db.GetAllAsync<Motorista>();
            var idsMotorista = ObterIdsMotoristaLogado(usuarios, motoristas);

            viagens = idsMotorista.Count > 0
                ? viagens.Where(v => !string.IsNullOrWhiteSpace(v.MotoristaId) &&
                                     idsMotorista.Contains(v.MotoristaId)).ToList()
                : new List<Viagem>();
        }
        var rotas = (await _db.GetAllAsync<Rota>()).ToDictionary(r => r.Id, r => r);
        var veiculos = (await _db.GetAllAsync<Veiculo>()).ToDictionary(v => v.Id, v => v);
        var categorias = await _db.GetAllAsync<Categoria>();
        var formas = await _db.GetAllAsync<FormaPagamento>();

        var vigSelId = ViagemSelecionada?.Id ?? ViagemIdParam;
        var catSelId = CategoriaSelecionada?.Id;
        var fpSelId = FormaPagamentoSelecionada?.Id;

        // 1. Viagens (prioriza Em Andamento no topo)
        Viagens.Clear();
        foreach (var vg in viagens
            .OrderByDescending(x => string.Equals(x.Status, "EM_ANDAMENTO", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(x => x.DataInicio ?? x.CriadoEm)
            .Take(30))
        {
            rotas.TryGetValue(vg.RotaId ?? "", out var rt);
            veiculos.TryGetValue(vg.VeiculoId ?? "", out var vc);

            var cod = vg.NumeroViagem.HasValue && vg.NumeroViagem.Value > 0 ? $"VG-{vg.NumeroViagem.Value}" : "VG";
            var placa = vc?.Placa?.ToUpperInvariant() ?? "Veículo";
            var trajeto = rt != null ? $"{rt.CidadeOrigem} → {rt.CidadeDestino}" : "Rota";
            var tag = string.Equals(vg.Status, "EM_ANDAMENTO", StringComparison.OrdinalIgnoreCase) ? "[Ativa] " : "";

            Viagens.Add(new ViagemOpcao
            {
                Id = vg.Id,
                Descricao = $"{tag}{cod} • {placa} • {trajeto}"
            });
        }

        // 2. Categorias de Saída / Despesa
        Categorias.Clear();
        var catsSaida = categorias.Where(c =>
            string.IsNullOrWhiteSpace(c.Tipo) ||
            c.Tipo.Contains("SAIDA", StringComparison.OrdinalIgnoreCase) ||
            c.Tipo.Contains("DESPESA", StringComparison.OrdinalIgnoreCase));

        foreach (var c in catsSaida.OrderBy(x => x.Nome))
        {
            Categorias.Add(new CategoriaOpcao { Id = c.Id, Nome = c.Nome });
        }

        // 3. Formas de Pagamento
        FormasPagamento.Clear();
        foreach (var f in formas.OrderBy(x => x.Nome))
        {
            FormasPagamento.Add(new FormaPagamentoOpcao { Id = f.Id, Nome = f.Nome });
        }

        ViagemSelecionada = !string.IsNullOrWhiteSpace(vigSelId)
            ? Viagens.FirstOrDefault(v => v.Id == vigSelId) ?? Viagens.FirstOrDefault()
            : Viagens.FirstOrDefault();

        CategoriaSelecionada = catSelId.HasValue
            ? Categorias.FirstOrDefault(c => c.Id == catSelId.Value) ?? Categorias.FirstOrDefault()
            : Categorias.FirstOrDefault();

        FormaPagamentoSelecionada = fpSelId.HasValue
            ? FormasPagamento.FirstOrDefault(f => f.Id == fpSelId.Value) ?? FormasPagamento.FirstOrDefault()
            : FormasPagamento.FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(DespesaId) && _despesaEmEdicao == null)
        {
            await CarregarDespesaExistenteAsync(DespesaId);
        }
    }

    private async Task CarregarDespesaExistenteAsync(string id)
    {
        _despesaEmEdicao = await _db.GetByIdAsync<Movimentacao>(id);
        if (_despesaEmEdicao == null) return;

        ViagemSelecionada = Viagens.FirstOrDefault(v => v.Id == _despesaEmEdicao.ViagemId) ?? ViagemSelecionada;
        CategoriaSelecionada = Categorias.FirstOrDefault(c => c.Id == _despesaEmEdicao.CategoriaId) ?? CategoriaSelecionada;
        FormaPagamentoSelecionada = FormasPagamento.FirstOrDefault(f => f.Id == _despesaEmEdicao.FormaPagamentoId) ?? FormaPagamentoSelecionada;

        Descricao = _despesaEmEdicao.Descricao ?? string.Empty;
        ValorTexto = _despesaEmEdicao.Valor.ToString("0.00", Pt);
        LitrosTexto = _despesaEmEdicao.QuantidadeLitros?.ToString("0.##", Pt) ?? string.Empty;
        StatusIndex = string.Equals(_despesaEmEdicao.Status, "PAGO", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
        DataDespesa = _despesaEmEdicao.DataVencimento == default ? DateTime.Today : _despesaEmEdicao.DataVencimento;
        DataPagamento = _despesaEmEdicao.DataPagamento ?? DataDespesa;

        if (!string.IsNullOrWhiteSpace(_despesaEmEdicao.ComprovanteUrl))
        {
            CaminhoComprovanteLocal = _despesaEmEdicao.ComprovanteUrl;
            NomeArquivoComprovante = Path.GetFileName(_despesaEmEdicao.ComprovanteUrl);
        }
    }

    [RelayCommand]
    private async Task EscolherComprovanteAsync()
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        var escolha = await pagina.DisplayActionSheetAsync(
            "Anexar Comprovante",
            "Cancelar",
            null,
            "Tirar Foto (Câmera)",
            "Escolher da Galeria");

        if (string.IsNullOrWhiteSpace(escolha) || escolha == "Cancelar")
            return;

        try
        {
            FileResult? foto = null;

            if (escolha.StartsWith("Tirar") && MediaPicker.Default.IsCaptureSupported)
                foto = await MediaPicker.Default.CapturePhotoAsync();
            else
                foto = await MediaPicker.Default.PickPhotoAsync();

            if (foto == null) return;

            var pastaComprovantes = Path.Combine(FileSystem.AppDataDirectory, "comprovantes");
            Directory.CreateDirectory(pastaComprovantes);

            var extensao = Path.GetExtension(foto.FileName);
            if (string.IsNullOrWhiteSpace(extensao)) extensao = ".jpg";

            var nomeFinal = $"comp_{DateTime.Now:yyyyMMdd_HHmmss}{extensao}";
            var caminhoDestino = Path.Combine(pastaComprovantes, nomeFinal);

            await using var origem = await foto.OpenReadAsync();
            await using var destino = File.OpenWrite(caminhoDestino);
            await origem.CopyToAsync(destino);

            CaminhoComprovanteLocal = caminhoDestino;
            NomeArquivoComprovante = nomeFinal;
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro na foto", $"Não foi possível anexar o comprovante: {ex.Message}");
        }
    }

    [RelayCommand]
    private void RemoverComprovante()
    {
        CaminhoComprovanteLocal = null;
        NomeArquivoComprovante = "Nenhum comprovante anexado";
    }

    [RelayCommand]
    private async Task SalvarAsync()
    {
        if (EstaSalvando || EhInspecao) return;

        if (ViagemSelecionada == null || string.IsNullOrWhiteSpace(ViagemSelecionada.Id))
        {
            await ExibirAlerta("Campo obrigatório", "Selecione a viagem associada à despesa.");
            return;
        }

        if (CategoriaSelecionada == null)
        {
            await ExibirAlerta("Campo obrigatório", "Selecione a categoria da despesa.");
            return;
        }

        if (string.IsNullOrWhiteSpace(Descricao))
        {
            await ExibirAlerta("Campo obrigatório", "Informe a descrição da despesa.");
            return;
        }

        if (!TryParseDecimal(ValorTexto, out var valor) || valor <= 0)
        {
            await ExibirAlerta("Valor inválido", "Informe um valor total maior que zero.");
            return;
        }

        decimal? litros = null;
        decimal? precoLitro = null;

        if (EhCombustivel)
        {
            if (!TryParseDecimal(LitrosTexto, out var qtdLitros) || qtdLitros <= 0)
            {
                await ExibirAlerta("Combustível", "Informe a quantidade de litros abastecidos.");
                return;
            }
            litros = qtdLitros;
            precoLitro = Math.Round(valor / qtdLitros, 2);
        }

        if (FormaPagamentoSelecionada == null)
        {
            await ExibirAlerta("Campo obrigatório", "Selecione a forma de pagamento.");
            return;
        }

        EstaSalvando = true;
        try
        {
            string? usuarioId = null;
            var emailLogado = _supabaseClient.Auth.CurrentUser?.Email;
            if (!string.IsNullOrWhiteSpace(emailLogado))
            {
                var usuarios = await _db.GetAllAsync<Usuario>();
                usuarioId = usuarios.FirstOrDefault(u =>
                    string.Equals(u.Email, emailLogado, StringComparison.OrdinalIgnoreCase))?.Id;
            }

            bool online = Connectivity.Current.NetworkAccess == NetworkAccess.Internet &&
                          _supabaseClient.Auth.CurrentSession != null;

            if (EhCriacao)
            {
                var idMov = Guid.NewGuid().ToString();
                var urlComprovante = online
                    ? await FazerUploadComprovanteAsync(idMov, CaminhoComprovanteLocal)
                    : CaminhoComprovanteLocal;

                var nova = new Movimentacao
                {
                    Id = idMov,
                    CategoriaId = CategoriaSelecionada.Id,
                    FormaPagamentoId = FormaPagamentoSelecionada.Id,
                    UsuarioLancamentoId = usuarioId,
                    ViagemId = ViagemSelecionada.Id,
                    Descricao = Descricao.Trim(),
                    Valor = valor,
                    QuantidadeLitros = litros,
                    PrecoLitro = precoLitro,
                    ComprovanteUrl = urlComprovante,
                    Status = EhPago ? "PAGO" : "PENDENTE",
                    DataVencimento = DataDespesa.Date,
                    DataPagamento = EhPago ? DataPagamento.Date : null,
                    Ativo = true,
                    CriadoEm = DateTime.UtcNow,
                    Sincronizado = online,
                    PrecisaAtualizar = false
                };

                if (online)
                {
                    var resp = await _supabaseClient.From<Movimentacao>().Insert(nova);
                    var salva = resp.Models.FirstOrDefault() ?? nova;
                    salva.Sincronizado = true;
                    await _db.SaveAsync(salva);
                    await ExibirAlerta("Sucesso", "Despesa registrada com sucesso!");
                }
                else
                {
                    await _db.SaveAsync(nova);
                    await ExibirAlerta("Salvo Offline", "Sem sinal no momento. A despesa e o comprovante foram salvos no aparelho e serão sincronizados automaticamente quando a internet voltar.");
                }
            }
            else if (_despesaEmEdicao != null)
            {
                var urlComprovante = online
                    ? await FazerUploadComprovanteAsync(_despesaEmEdicao.Id, CaminhoComprovanteLocal)
                    : CaminhoComprovanteLocal;

                _despesaEmEdicao.CategoriaId = CategoriaSelecionada.Id;
                _despesaEmEdicao.FormaPagamentoId = FormaPagamentoSelecionada.Id;
                _despesaEmEdicao.ViagemId = ViagemSelecionada.Id;
                _despesaEmEdicao.Descricao = Descricao.Trim();
                _despesaEmEdicao.Valor = valor;
                _despesaEmEdicao.QuantidadeLitros = litros;
                _despesaEmEdicao.PrecoLitro = precoLitro;
                _despesaEmEdicao.ComprovanteUrl = urlComprovante;
                _despesaEmEdicao.Status = EhPago ? "PAGO" : "PENDENTE";
                _despesaEmEdicao.DataVencimento = DataDespesa.Date;
                _despesaEmEdicao.DataPagamento = EhPago ? DataPagamento.Date : null;

                if (online)
                {
                    await _supabaseClient.From<Movimentacao>().Update(_despesaEmEdicao);
                    _despesaEmEdicao.Sincronizado = true;
                    _despesaEmEdicao.PrecisaAtualizar = false;
                    await _db.SaveAsync(_despesaEmEdicao);
                    await ExibirAlerta("Sucesso", "Despesa atualizada com sucesso!");
                }
                else
                {
                    _despesaEmEdicao.PrecisaAtualizar = true;
                    await _db.SaveAsync(_despesaEmEdicao);
                    await ExibirAlerta("Atualizado Offline", "Alteração salva localmente e será enviada assim que o sinal voltar.");
                }
            }

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro ao salvar", $"Não foi possível registrar a despesa: {ex.Message}");
        }
        finally
        {
            EstaSalvando = false;
        }
    }

    private async Task<string?> FazerUploadComprovanteAsync(string movimentacaoId, string? caminhoAtual)
    {
        if (string.IsNullOrWhiteSpace(caminhoAtual))
            return null;

        if (caminhoAtual.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            return caminhoAtual;

        if (!File.Exists(caminhoAtual))
            return null;

        var extensao = Path.GetExtension(caminhoAtual);
        if (string.IsNullOrWhiteSpace(extensao)) extensao = ".jpg";

        var nomeRemoto = $"{movimentacaoId}{extensao.ToLowerInvariant()}";
        var bytes = await File.ReadAllBytesAsync(caminhoAtual);

        await _supabaseClient.Storage
            .From("comprovantes")
            .Upload(bytes, nomeRemoto, new Supabase.Storage.FileOptions
            {
                Upsert = true,
                ContentType = extensao.Equals(".png", StringComparison.OrdinalIgnoreCase)
                    ? "image/png"
                    : "image/jpeg"
            });

        return _supabaseClient.Storage.From("comprovantes").GetPublicUrl(nomeRemoto);
    }

    [RelayCommand]
    private async Task AbrirComprovanteAsync()
    {
        if (string.IsNullOrWhiteSpace(CaminhoComprovanteLocal)) return;

        try
        {
            if (CaminhoComprovanteLocal.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                await Launcher.Default.OpenAsync(new Uri(CaminhoComprovanteLocal));
            else if (File.Exists(CaminhoComprovanteLocal))
                await Launcher.Default.OpenAsync(new OpenFileRequest("Comprovante", new ReadOnlyFile(CaminhoComprovanteLocal)));
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível abrir o comprovante: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task CancelarAsync() => await Shell.Current.GoToAsync("..");

    private static bool TryParseDecimal(string? texto, out decimal valor)
    {
        var limpo = (texto ?? string.Empty).Trim().Replace("R$", "").Replace(".", "").Replace(",", ".").Trim();
        return decimal.TryParse(limpo, NumberStyles.Any, CultureInfo.InvariantCulture, out valor);
    }

    private static async Task ExibirAlerta(string titulo, string mensagem)
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina != null)
            await pagina.DisplayAlertAsync(titulo, mensagem, "OK");
    }

    private HashSet<string> ObterIdsMotoristaLogado(List<Usuario> usuarios, List<Motorista> motoristas)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var authId = _supabaseClient.Auth.CurrentUser?.Id;
        var authEmail = _supabaseClient.Auth.CurrentUser?.Email;

        if (!string.IsNullOrWhiteSpace(authId))
            ids.Add(authId);

        var usuario = (!string.IsNullOrWhiteSpace(authId)
                ? usuarios.FirstOrDefault(u => string.Equals(u.Id, authId, StringComparison.OrdinalIgnoreCase))
                : null)
            ?? (!string.IsNullOrWhiteSpace(authEmail)
                ? usuarios.FirstOrDefault(u => string.Equals(u.Email, authEmail, StringComparison.OrdinalIgnoreCase))
                : null)
            ?? (!string.IsNullOrWhiteSpace(SessaoPerfil.NomeUsuario)
                ? usuarios.FirstOrDefault(u => string.Equals(u.Nome, SessaoPerfil.NomeUsuario, StringComparison.OrdinalIgnoreCase))
                : null);

        if (usuario != null)
        {
            ids.Add(usuario.Id);
            foreach (var m in motoristas.Where(m => string.Equals(m.UsuarioId, usuario.Id, StringComparison.OrdinalIgnoreCase)))
                ids.Add(m.Id);
        }

        return ids;
    }
}