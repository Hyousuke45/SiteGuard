using System;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SiteGuard.Application.Interfaces;
using SiteGuard.Application.Services;
using SiteGuard.Desktop.ViewModels;
using SiteGuard.Desktop.Views;
using SiteGuard.Infrastructure.Persistence;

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

        string dbFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SiteGuardCV");
        Directory.CreateDirectory(dbFolder);
        string dbPath = Path.Combine(dbFolder, "siteguard.db");

        services.AddDbContext<AppDbContext>(
            options => options.UseSqlite($"Data Source={dbPath}"),
            ServiceLifetime.Transient);

        services.AddTransient<IAlertRepository, AlertRepository>();
        services.AddTransient<AlertService>();
        services.AddTransient<MainViewModel>();

        Services = services.BuildServiceProvider();





        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.EnsureCreated();
            DatabaseSeeder.SeedAsync(db).GetAwaiter().GetResult();
        }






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