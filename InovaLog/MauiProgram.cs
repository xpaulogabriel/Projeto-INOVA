using CommunityToolkit.Maui;
using InovaLog.Services;
using InovaLog.ViewModels;
using InovaLog.Views;
using Microsoft.Extensions.Logging;
using SkiaSharp.Views.Maui.Controls.Hosting;
using LiveChartsCore.SkiaSharpView.Maui;
using System.Reflection;

namespace InovaLog;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit() // StatusBarBehavior
            .UseSkiaSharp() // base do gráfico
            .UseLiveCharts() // gráfico LiveCharts
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                fonts.AddFont("Poppins-Regular.ttf", "PoppinsRegular");
                fonts.AddFont("Poppins-Bold.ttf", "PoppinsBold");
                fonts.AddFont("Poppins-SemiBold.ttf", "PoppinsSemiBold");
                fonts.AddFont("Poppins-Medium.ttf", "PoppinsMedium");
            });

        // Tira a linha embaixo dos campos de texto (Entry)
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("SemLinha", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.SetBackgroundColor(Android.Graphics.Color.Transparent);
#elif WINDOWS
            var transparente = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);

            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
            handler.PlatformView.Resources["TextControlBorderThemeThickness"] = new Microsoft.UI.Xaml.Thickness(0);
            handler.PlatformView.Resources["TextControlBorderThemeThicknessFocused"] = new Microsoft.UI.Xaml.Thickness(0);
            handler.PlatformView.Resources["TextControlBorderBrush"] = transparente;
            handler.PlatformView.Resources["TextControlBorderBrushPointerOver"] = transparente;
            handler.PlatformView.Resources["TextControlBorderBrushFocused"] = transparente;
#endif
        });

        Microsoft.Maui.Handlers.PickerHandler.Mapper.AppendToMapping("SemLinhaPicker", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.SetBackgroundColor(Android.Graphics.Color.Transparent);
#endif
        });

        // 1. Configuração do Supabase e Serviços
        var options = new Supabase.SupabaseOptions
        {
            AutoRefreshToken = true,
            AutoConnectRealtime = false
        };

        builder.Services.AddSingleton(provider =>
            new Supabase.Client(Secrets.SupabaseUrl, Secrets.SupabaseKey, options));
        builder.Services.AddSingleton<AuthService>();

        // 2. Registo de ViewModels
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<EsqueciSenhaViewModel>();
        builder.Services.AddTransient<InformacoesLoginViewModel>();
        builder.Services.AddTransient<FinanceiroViewModel>();
        builder.Services.AddTransient<GestorFrotasViewModel>();
        builder.Services.AddTransient<MotoristasPage>();
        builder.Services.AddTransient<GastoEstradaPage>();

        // 3. Registo de Views (Pré-Login)
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<EsqueciSenhaPage>();
        builder.Services.AddTransient<InformacoesLoginPage>();

        // 4. Registo de Views (Sistema Interno Pós-Login)
        builder.Services.AddTransient<HomePage>();
        builder.Services.AddTransient<FinanceiroPage>();
        builder.Services.AddTransient<NovaDespesaPag>();
        builder.Services.AddTransient<NovaRotaPage>();
        builder.Services.AddTransient<GestorFrotasPage>();

        // 5. Registro de Banco offline e Sincronização
        builder.Services.AddSingleton<DatabaseService>();
        builder.Services.AddSingleton<HttpClient>();
        builder.Services.AddSingleton(sp => new SyncService(
            sp.GetRequiredService<DatabaseService>(),
            sp.GetRequiredService<HttpClient>(),
            sp.GetRequiredService<Supabase.Client>(),
            Secrets.SupabaseUrl,
            Secrets.SupabaseKey));

        // 6. Relação de cadastro usuário
        builder.Services.AddTransient<CadastroUsuarioViewModel>();
        builder.Services.AddTransient<CadastroUsuarioPage>();
        builder.Services.AddTransient<ConfiguracoesViewModel>();
        builder.Services.AddTransient<ConfiguracoesPage>();

        builder.Services.AddTransient<HomeViewModel>();
        builder.Services.AddTransient<HomePage>();
        builder.Services.AddTransient<MinhaContaViewModel>();
        builder.Services.AddTransient<MinhaContaPage>();

        // 7. Registro de Frota
        builder.Services.AddTransient<NovoVeiculoViewModel>();
        builder.Services.AddTransient<NovoVeiculoPage>();
        builder.Services.AddTransient<NovaRotaViewModel>();
        builder.Services.AddTransient<NovaRotaPage>();
        builder.Services.AddTransient<ManutencaoPlanoKmViewModel>();
        builder.Services.AddTransient<ManutencaoPlanoKmPage>();

        // 8. Registro de Viagem:

        builder.Services.AddTransient<MotoristasViewModel>();
        builder.Services.AddTransient<MotoristasPage>();
        builder.Services.AddTransient<NovaViagemViewModel>();
        builder.Services.AddTransient<NovaViagemPage>();
        builder.Services.AddTransient<GastoEstradaViewModel>();
        builder.Services.AddTransient<GastoEstradaPage>();
        builder.Services.AddTransient<ExtratoViagemViewModel>();
        builder.Services.AddTransient<ExtratoViagemPage>();

        // 9. Registro do Financeiro:

        builder.Services.AddTransient<FinanceiroViewModel>();
        builder.Services.AddTransient<FinanceiroPage>();
        builder.Services.AddTransient<NovaMovimentacaoViewModel>();
        builder.Services.AddTransient<NovaDespesaPag>();
        builder.Services.AddTransient<NovaDividaViewModel>();
        builder.Services.AddTransient<NovaDividaPage>();



#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}