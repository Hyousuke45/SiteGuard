using System;
using System.Net.Http;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using SiteGuard.Application.Interfaces;
using SiteGuard.Desktop.Services;
using SiteGuard.Desktop.ViewModels;
using SiteGuard.Desktop.Views;

namespace SiteGuard.Desktop;

public partial class App : Avalonia.Application
{
    public IServiceProvider? Services { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var services = new ServiceCollection();

        var apiUrl = Environment.GetEnvironmentVariable("SITEGUARD_API_URL");
        if (string.IsNullOrWhiteSpace(apiUrl))
            apiUrl = "http://127.0.0.1:8000/api/v1/";

        services.AddSingleton(_ => new HttpClient
        {
            BaseAddress = new Uri(apiUrl.Trim().TrimEnd('/') + '/', UriKind.Absolute),
            Timeout = TimeSpan.FromSeconds(10)
        });
        services.AddSingleton<IAlertService, ApiAlertService>();
        services.AddTransient<MainViewModel>();

        Services = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWin = new MainWindow
            {
                DataContext = Services.GetRequiredService<MainViewModel>()
            };
            desktop.MainWindow = mainWin;
            mainWin.Show();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
