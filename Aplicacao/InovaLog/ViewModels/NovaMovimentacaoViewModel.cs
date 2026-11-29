using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;
using Microsoft.Maui.Media;
using Microsoft.Maui.Storage;

namespace InovaLog.ViewModels;

[QueryProperty(nameof(MovimentacaoId), "MovimentacaoId")]
[QueryProperty(nameof(Modo), "Modo")]
public partial class NovaMovimentacaoViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");

    private readonly Supabase.Client _supabaseClient;
    private readonly DatabaseService _db;
    private Movimentacao? _movEmEdicao;
    private List<Categoria> _todasCategorias = new();

    public ObservableCollection<CategoriaOpcao> CategoriasFiltradas { get; } = new();
    public ObservableCollection<ViagemOpcao> Viagens { get; } = new();
    public ObservableCollection<FormaPagamentoOpcao> FormasPagamento { get; } = new();

    [ObservableProperty] private string? movimentacaoId;
    [ObservableProperty] private string modo = "criar";

    // 0 = Despesa (Saída) | 1 = Receita (Entrada)
    [ObservableProperty] private int tipoLancamentoIndex = 0;

    [ObservableProperty] private CategoriaOpcao? categoriaSelecionada;
    [ObservableProperty] private ViagemOpcao? viagemSelecionada;
    [ObservableProperty] private FormaPagamentoOpcao? formaPagamentoSelecionada;

    [ObservableProperty] private string descricao = string.Empty;
    [ObservableProperty] private string valorTexto = string.Empty;
    [ObservableProperty] private string litrosTexto = string.Empty;
    [ObservableProperty] private string precoLitroTexto = "R$ 0,00 / L";

    // 0 = Pago / Recebido | 1 = Pendente
    [ObservableProperty] private int statusIndex = 0;
    [ObservableProperty] private DateTime dataVencimento = DateTime.Today;
    [ObservableProperty] private DateTime dataPagamento = DateTime.Today;

    [ObservableProperty] private string? caminhoComprovanteLocal;
    [ObservableProperty] private string nomeArquivoComprovante = "Nenhum comprovante anexado";
    [ObservableProperty] private bool estaSalvando;

    public bool EhCriacao => string.Equals(Modo, "criar", StringComparison.OrdinalIgnoreCase);
    public bool EhInspecao => string.Equals(Modo, "inspecionar", StringComparison.OrdinalIgnoreCase);
    public bool PodeEditar => !EhInspecao;
    public bool MostrarBotaoSalvar => !EhInspecao;
    public bool PodeSalvar => !EstaSalvando && !EhInspecao;

    public bool EhEntrada => TipoLancamentoIndex == 1;
    public bool EhPago => StatusIndex == 0;
    public bool TemComprovante => !string.IsNullOrWhiteSpace(CaminhoComprovanteLocal);

    public bool EhCombustivel =>
        !EhEntrada && CategoriaSelecionada != null &&
        (CategoriaSelecionada.Nome.Contains("combust", StringComparison.OrdinalIgnoreCase) ||
         CategoriaSelecionada.Nome.Contains("diesel", StringComparison.OrdinalIgnoreCase));

    public string TituloPagina => Modo?.ToLowerInvariant() switch
    {
        "editar" => "Editar Lançamento",
        "inspecionar" => "Inspecionar Lançamento",
        _ => EhEntrada ? "Nova Receita" : "Nova Despesa"
    };

    public string TextoBotaoSalvar => EhCriacao ? "SALVAR" : "ATUALIZAR";
    public string TextoBotaoCancelar => EhInspecao ? "FECHAR" : "CANCELAR";

    public NovaMovimentacaoViewModel(Supabase.Client supabaseClient, DatabaseService db)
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

    partial void OnTipoLancamentoIndexChanged(int value)
    {
        OnPropertyChanged(nameof(EhEntrada));
        OnPropertyChanged(nameof(EhCombustivel));
        OnPropertyChanged(nameof(TituloPagina));
        AtualizarCategoriasPorTipo();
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
            PrecoLitroTexto = $"{(valor / litros).ToString("C2", Pt)} / L";
        else
            PrecoLitroTexto = "R$ 0,00 / L";
    }

    public async Task InicializarAsync()
    {
        await PopularListasDoCacheAsync();

        try
        {
            if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet &&
                _supabaseClient.Auth.CurrentSession != null)
            {
                var respCat = await _supabaseClient.From<Categoria>().Get();
                var respFp = await _supabaseClient.From<FormaPagamento>().Get();
                var respVig = await _supabaseClient.From<Viagem>().Get();
                var respRot = await _supabaseClient.From<Rota>().Get();
                var respVeic = await _supabaseClient.From<Veiculo>().Get();

                if (respCat.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respCat.Models);
                if (respFp.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respFp.Models);
                await _db.ReplaceAllSyncedAsync(respVig.Models);
                if (respRot.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respRot.Models);
                if (respVeic.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respVeic.Models);

                await PopularListasDoCacheAsync();
            }
        }
        catch { }
    }

    private async Task PopularListasDoCacheAsync()
    {
        _todasCategorias = await _db.GetAllAsync<Categoria>();
        var formas = await _db.GetAllAsync<FormaPagamento>();
        var viagens = await _db.GetAllAsync<Viagem>();
        var rotas = (await _db.GetAllAsync<Rota>()).ToDictionary(r => r.Id, r => r);
        var veiculos = (await _db.GetAllAsync<Veiculo>()).ToDictionary(v => v.Id, v => v);

        var vigSelId = ViagemSelecionada?.Id;
        var fpSelId = FormaPagamentoSelecionada?.Id;

        AtualizarCategoriasPorTipo();

        Viagens.Clear();
        Viagens.Add(new ViagemOpcao { Id = null, Descricao = "Sem vínculo com viagem (Geral / Fixo)" });
        foreach (var vg in viagens.OrderByDescending(x => x.DataInicio ?? x.CriadoEm).Take(30))
        {
            rotas.TryGetValue(vg.RotaId ?? "", out var rt);
            veiculos.TryGetValue(vg.VeiculoId ?? "", out var vc);
            var cod = vg.NumeroViagem.HasValue && vg.NumeroViagem.Value > 0 ? $"VG-{vg.NumeroViagem.Value}" : "VG";
            var placa = vc?.Placa?.ToUpperInvariant() ?? "Veículo";
            var trajeto = rt != null ? $"{rt.CidadeOrigem} → {rt.CidadeDestino}" : "Rota";
            Viagens.Add(new ViagemOpcao { Id = vg.Id, Descricao = $"{cod} • {placa} • {trajeto}" });
        }

        FormasPagamento.Clear();
        foreach (var f in formas.OrderBy(x => x.Nome))
            FormasPagamento.Add(new FormaPagamentoOpcao { Id = f.Id, Nome = f.Nome });

        ViagemSelecionada = Viagens.FirstOrDefault(v => v.Id == vigSelId) ?? Viagens.FirstOrDefault();
        FormaPagamentoSelecionada = fpSelId.HasValue
            ? FormasPagamento.FirstOrDefault(f => f.Id == fpSelId.Value) ?? FormasPagamento.FirstOrDefault()
            : FormasPagamento.FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(MovimentacaoId) && _movEmEdicao == null)
            await CarregarMovimentacaoExistenteAsync(MovimentacaoId);
    }

    private void AtualizarCategoriasPorTipo()
    {
        var atualId = CategoriaSelecionada?.Id;
        CategoriasFiltradas.Clear();

        var filtradas = EhEntrada
            ? _todasCategorias.Where(c => string.Equals(c.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase))
            : _todasCategorias.Where(c => !string.Equals(c.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase));

        foreach (var c in filtradas.OrderBy(x => x.Nome))
            CategoriasFiltradas.Add(new CategoriaOpcao { Id = c.Id, Nome = c.Nome });

        CategoriaSelecionada = atualId.HasValue
            ? CategoriasFiltradas.FirstOrDefault(c => c.Id == atualId.Value) ?? CategoriasFiltradas.FirstOrDefault()
            : CategoriasFiltradas.FirstOrDefault();
    }

    private async Task CarregarMovimentacaoExistenteAsync(string id)
    {
        _movEmEdicao = await _db.GetByIdAsync<Movimentacao>(id);
        if (_movEmEdicao == null) return;

        var cat = _todasCategorias.FirstOrDefault(c => c.Id == _movEmEdicao.CategoriaId);
        TipoLancamentoIndex = string.Equals(cat?.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        AtualizarCategoriasPorTipo();

        CategoriaSelecionada = CategoriasFiltradas.FirstOrDefault(c => c.Id == _movEmEdicao.CategoriaId) ?? CategoriaSelecionada;
        ViagemSelecionada = Viagens.FirstOrDefault(v => v.Id == _movEmEdicao.ViagemId) ?? Viagens.FirstOrDefault();
        FormaPagamentoSelecionada = FormasPagamento.FirstOrDefault(f => f.Id == _movEmEdicao.FormaPagamentoId) ?? FormaPagamentoSelecionada;

        Descricao = _movEmEdicao.Descricao ?? string.Empty;
        ValorTexto = _movEmEdicao.Valor.ToString("0.00", Pt);
        LitrosTexto = _movEmEdicao.QuantidadeLitros?.ToString("0.##", Pt) ?? string.Empty;
        StatusIndex = string.Equals(_movEmEdicao.Status, "PAGO", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
        DataVencimento = _movEmEdicao.DataVencimento == default ? DateTime.Today : _movEmEdicao.DataVencimento;
        DataPagamento = _movEmEdicao.DataPagamento ?? DataVencimento;

        if (!string.IsNullOrWhiteSpace(_movEmEdicao.ComprovanteUrl))
        {
            CaminhoComprovanteLocal = _movEmEdicao.ComprovanteUrl;
            NomeArquivoComprovante = Path.GetFileName(_movEmEdicao.ComprovanteUrl);
        }
    }

    [RelayCommand]
    private async Task EscolherComprovanteAsync()
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        var escolha = await pagina.DisplayActionSheetAsync("Anexar Comprovante", "Cancelar", null, "Tirar Foto (Câmera)", "Escolher da Galeria");
        if (string.IsNullOrWhiteSpace(escolha) || escolha == "Cancelar") return;

        try
        {
            var foto = escolha.StartsWith("Tirar") && MediaPicker.Default.IsCaptureSupported
                ? await MediaPicker.Default.CapturePhotoAsync()
                : await MediaPicker.Default.PickPhotoAsync();

            if (foto == null) return;

            var pasta = Path.Combine(FileSystem.AppDataDirectory, "comprovantes");
            Directory.CreateDirectory(pasta);
            var ext = Path.GetExtension(foto.FileName);
            if (string.IsNullOrWhiteSpace(ext)) ext = ".jpg";
            var nomeFinal = $"comp_{DateTime.Now:yyyyMMdd_HHmmss}{ext}";
            var destinoPath = Path.Combine(pasta, nomeFinal);

            await using var origem = await foto.OpenReadAsync();
            await using var destino = File.OpenWrite(destinoPath);
            await origem.CopyToAsync(destino);

            CaminhoComprovanteLocal = destinoPath;
            NomeArquivoComprovante = nomeFinal;
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível anexar: {ex.Message}");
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

        if (CategoriaSelecionada == null || FormaPagamentoSelecionada == null)
        {
            await ExibirAlerta("Campos obrigatórios", "Selecione a categoria e a forma de pagamento.");
            return;
        }

        if (string.IsNullOrWhiteSpace(Descricao))
        {
            await ExibirAlerta("Campo obrigatório", "Informe a descrição do lançamento.");
            return;
        }

        if (!TryParseDecimal(ValorTexto, out var valor) || valor <= 0)
        {
            await ExibirAlerta("Valor inválido", "Informe um valor maior que zero.");
            return;
        }

        decimal? litros = null;
        if (EhCombustivel)
        {
            if (!TryParseDecimal(LitrosTexto, out var qtd) || qtd <= 0)
            {
                await ExibirAlerta("Combustível", "Informe a quantidade de litros.");
                return;
            }
            litros = qtd;
        }

        EstaSalvando = true;
        try
        {
            string? usuarioId = null;
            var emailLogado = _supabaseClient.Auth.CurrentUser?.Email;
            if (!string.IsNullOrWhiteSpace(emailLogado))
            {
                var usuarios = await _db.GetAllAsync<Usuario>();
                usuarioId = usuarios.FirstOrDefault(u => string.Equals(u.Email, emailLogado, StringComparison.OrdinalIgnoreCase))?.Id;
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
                    ViagemId = ViagemSelecionada?.Id,
                    Descricao = Descricao.Trim(),
                    Valor = valor,
                    QuantidadeLitros = litros,
                    ComprovanteUrl = urlComprovante,
                    Status = EhPago ? "PAGO" : "PENDENTE",
                    DataVencimento = DataVencimento.Date,
                    DataPagamento = EhPago ? DataPagamento.Date : null,
                    Ativo = true,
                    CriadoEm = DateTime.UtcNow,
                    Sincronizado = online,
                    PrecisaAtualizar = false
                };

                if (online)
                {
                    var resp = await _supabaseClient.From<Movimentacao>().Insert(nova);
                    await _db.SaveAsync(resp.Models.FirstOrDefault() ?? nova);
                    await ExibirAlerta("Sucesso", "Lançamento salvo com sucesso!");
                }
                else
                {
                    await _db.SaveAsync(nova);
                    await ExibirAlerta("Salvo Offline", "Sem internet no momento. O lançamento foi salvo no aparelho e será sincronizado automaticamente quando o sinal voltar.");
                }
            }
            else if (_movEmEdicao != null)
            {
                var urlComprovante = online
                    ? await FazerUploadComprovanteAsync(_movEmEdicao.Id, CaminhoComprovanteLocal)
                    : CaminhoComprovanteLocal;

                _movEmEdicao.CategoriaId = CategoriaSelecionada.Id;
                _movEmEdicao.FormaPagamentoId = FormaPagamentoSelecionada.Id;
                _movEmEdicao.ViagemId = ViagemSelecionada?.Id;
                _movEmEdicao.Descricao = Descricao.Trim();
                _movEmEdicao.Valor = valor;
                _movEmEdicao.QuantidadeLitros = litros;
                _movEmEdicao.ComprovanteUrl = urlComprovante;
                _movEmEdicao.Status = EhPago ? "PAGO" : "PENDENTE";
                _movEmEdicao.DataVencimento = DataVencimento.Date;
                _movEmEdicao.DataPagamento = EhPago ? DataPagamento.Date : null;

                if (online)
                {
                    _movEmEdicao.Sincronizado = true;
                    _movEmEdicao.PrecisaAtualizar = false;
                    await _supabaseClient.From<Movimentacao>().Update(_movEmEdicao);
                    await _db.SaveAsync(_movEmEdicao);
                    await ExibirAlerta("Sucesso", "Lançamento atualizado com sucesso!");
                }
                else
                {
                    _movEmEdicao.PrecisaAtualizar = true;
                    await _db.SaveAsync(_movEmEdicao);
                    await ExibirAlerta("Atualizado Offline", "Alteração salva localmente. Será enviada ao servidor assim que a conexão voltar.");
                }
            }

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro ao salvar", $"Não foi possível salvar: {ex.Message}");
        }
        finally
        {
            EstaSalvando = false;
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

    private async Task<string?> FazerUploadComprovanteAsync(string movimentacaoId, string? caminhoAtual)
    {
        if (string.IsNullOrWhiteSpace(caminhoAtual))
            return null;

        // Já está na nuvem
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
                ContentType = extensao.Equals(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg"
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
            {
                await Launcher.Default.OpenAsync(new Uri(CaminhoComprovanteLocal));
            }
            else if (File.Exists(CaminhoComprovanteLocal))
            {
                await Launcher.Default.OpenAsync(new OpenFileRequest("Comprovante", new ReadOnlyFile(CaminhoComprovanteLocal)));
            }
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível abrir o comprovante: {ex.Message}");
        }
    }
}