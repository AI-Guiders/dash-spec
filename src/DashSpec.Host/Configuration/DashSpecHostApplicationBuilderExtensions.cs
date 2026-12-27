using System.Globalization;
using DashSpec.Abstractions.Hosting;
using DashSpec.Abstractions.Viewer;
using DashSpec.Abstractions.Viz;
using DashSpec.Compiler.Contract;
using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using DashSpec.Host.Data;
using DashSpec.Host.Plugins;
using DashSpec.Host.Security;
using DashSpec.Host.Services.Abstractions;
using DashSpec.Host.Services.Connectors;
using DashSpec.Host.Services.Dev;
using DashSpec.Host.Services.Diagnostics;
using DashSpec.Host.Services.Health;
using DashSpec.Host.Services.Loading;
using DashSpec.Composition.Plugins;
using DashSpec.Host.Services.Settings;
using DashSpec.Surface.Blazor;
using DashSpec.Surface.Blazor.Commands;
using DashSpec.Surface.Blazor.Configuration;
using DashSpec.Surface.Blazor.Services.Presentation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OutWit.Database.EntityFramework.Extensions;

namespace DashSpec.Host.Configuration;

/// <summary>DashSpec host deploy entry: bootstrap, DB, git, connectors, viewer wiring (viewer-migration-checklist, step B3.4).</summary>
public static class DashSpecHostApplicationBuilderExtensions
{
    public static async Task<DashSpecHostStartup> AddDashSpecHostAsync(
        this WebApplicationBuilder builder)
    {
        var serviceName = "DashSpecHost";
        if (OperatingSystem.IsWindows())
        {
            builder.Host.UseWindowsService(options => options.ServiceName = serviceName);
        }

        var bootstrapServices = new ServiceCollection();
        bootstrapServices.AddLogging();
        bootstrapServices.AddDashSpecHostInfrastructure();
#pragma warning disable ASP0000
        await using var bootstrapProvider = bootstrapServices.BuildServiceProvider();
#pragma warning restore ASP0000

        var reportCompiler = bootstrapProvider.GetRequiredService<IReportCompiler>();
        var hostBootstrap = bootstrapProvider.GetRequiredService<IHostBootstrap>();
        var hostDatabase = bootstrapProvider.GetRequiredService<IHostDatabaseInitializer>();
        var tomlLoader = bootstrapProvider.GetRequiredService<IDashSpecTomlLoader>();
        var pathResolver = bootstrapProvider.GetRequiredService<IHostPathResolver>();

        var (bootstrap, hostShell) = hostBootstrap.LoadBootstrapWithHost(builder.Environment);
        if (OperatingSystem.IsWindows() && !string.IsNullOrWhiteSpace(bootstrap.Host.ServiceName))
        {
            serviceName = bootstrap.Host.ServiceName;
        }

        var catalog = hostBootstrap.LoadCatalog(bootstrap, builder.Environment.ContentRootPath);
        var catalogState = new CatalogSourceState(catalog);
        var defaultSpecPath = hostBootstrap.ResolveActiveSpecFullPath(catalog);
        var dashSpecToml = hostBootstrap.Load(builder.Environment);
        var defaultSpecText = await File.ReadAllTextAsync(defaultSpecPath);
        var startupConfigPath = pathResolver.ResolveRuntimeConfigPath(defaultSpecPath, defaultSpecText);
        var startupRuntimeReference = reportCompiler.ReadRuntimePath(defaultSpecText)
            ?? throw new InvalidOperationException("Default catalog entry .dashspec must declare @runtime.");

        var accessOptions = new DashSpecAccessOptions { ApiKey = bootstrap.Access.ApiKey };
        builder.Configuration.AddInMemoryCollection(tomlLoader.FlattenCatalogGit(bootstrap));
        builder.Configuration.AddInMemoryCollection(tomlLoader.Flatten(dashSpecToml));

        var uiCulture = ResolveUiCulture(bootstrap.Presentation.Language);
        var displayTimeZone = DashboardCultureAmbient.ResolveTimeZone(bootstrap.Presentation.DisplayTimeZone);
        LabelFormat.DisplayTimeZone = displayTimeZone;
        LabelFormat.UiCulture = uiCulture;
        TooltipTemplate.CellValueFormatter = static value => LabelFormat.FormatObject(value);

        // SQL dialects register lazily inside Execution.Compilation — but row-source plugins
        // may resolve a dialect before anything compiled a query (fresh process, file-watcher
        // reparse). Register the built-ins eagerly so the registry is never observed empty.
        DashSpec.Execution.Compilation.SqlDialectResolver.Resolve(
            DashSpec.Modeling.Parse.Document.SqlDialect.TSql);

        // UI copy SSOT is resx (host/host/ui-copy-ssot): IStringLocalizer reads CurrentUICulture.
        // RequestLocalization middleware covers HTTP; Blazor Server circuits render on pool threads,
        // so the process-wide default UI culture must match the host language too.
        CultureInfo.DefaultThreadCurrentUICulture = uiCulture;

        builder.Services.AddLocalization();
        builder.Services.Configure<RequestLocalizationOptions>(options =>
        {
            var supported = new[]
            {
                CultureInfo.GetCultureInfo("ru-RU"),
                CultureInfo.GetCultureInfo("en-US"),
                CultureInfo.GetCultureInfo("en-GB"),
            };
            options.SupportedCultures = supported;
            options.SupportedUICultures = supported;
            options.DefaultRequestCulture = new RequestCulture(uiCulture);

            // Host language is the SSOT (presentation/localization/report-culture-defaults: applied on host restart).
            // Default providers would let the browser's Accept-Language override it.
            options.RequestCultureProviders.Clear();
        });

        var defaultSpecRelativePath = pathResolver.ToHostSpecReference(
            builder.Environment.ContentRootPath,
            defaultSpecPath);
        var defaultSpecDirectory = Path.GetDirectoryName(defaultSpecPath)!;

        builder.Services.AddSingleton(bootstrap);
        builder.Services.AddSingleton(hostShell);
        builder.Services.AddSingleton(catalogState);
        builder.Services.AddSingleton(accessOptions);
        builder.Services.AddSingleton<DashSpecAccessValidator>();
        builder.Services.AddSingleton<IHostAccessValidator>(sp => sp.GetRequiredService<DashSpecAccessValidator>());
        builder.Services.AddSingleton(new DashSpecHostContext
        {
            StartupRuntimeConfigPath = startupConfigPath,
            StartupRuntimeReference = startupRuntimeReference,
            DefaultSpecRelativePath = defaultSpecRelativePath,
            DefaultSpecDirectory = defaultSpecDirectory,
            Catalog = catalog,
            HostShell = hostShell,
        });

        builder.Services.AddDashSpecBlazorViewerShell();
        builder.Services.AddDashSpecHostViewerPorts();

        var dataProtectionKeys = Path.Combine(builder.Environment.ContentRootPath, "data-protection-keys");
        Directory.CreateDirectory(dataProtectionKeys);
        builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeys))
            .SetApplicationName("DashSpec.Host");

        using var pluginLoggerFactory = LoggerFactory.Create(logging => logging.AddConsole());
        var pluginLogger = pluginLoggerFactory.CreateLogger("DashSpec.Plugins");

        var contributorRegistry = DashSpecPluginLoader.RegisterPlugins(
            builder.Services,
            builder.Configuration,
            builder.Environment,
            DashSpecPluginLoader.LoadManifest(dashSpecToml),
            pluginLogger);

        // Render stack selection (presentation/render-stack/stack-as-plugin-family): after plugin composition — the
        // active stack is the spine plugin whose Id is the host's `render`, and it has registered its IRenderStack by now.
        // The color_scheme token flows to the stack as-is — each stack reads it its own way.
        var hostStackName = string.IsNullOrWhiteSpace(bootstrap.Presentation.RenderStack)
            ? "radzen"
            : bootstrap.Presentation.RenderStack.Trim();
        var registeredStacks = builder.Services
            .Where(d => d.ServiceType == typeof(IRenderStack))
            .Select(d => d.ImplementationInstance as IRenderStack
                ?? (d.ImplementationType is { } t ? (IRenderStack)Activator.CreateInstance(t)! : null))
            .Where(s => s is not null)
            .Cast<IRenderStack>()
            .ToArray();
        var activeStack = RenderStackChoice.Pick(registeredStacks, hostStackName);

        var renderStackSettings = new RenderStackSettings
        {
            HostStack = hostStackName,
            ColorScheme = string.IsNullOrWhiteSpace(bootstrap.Presentation.ColorScheme)
                ? activeStack.DefaultThemeToken
                : bootstrap.Presentation.ColorScheme.Trim(),
            DefaultThemeToken = activeStack.DefaultThemeToken,
            Themes = activeStack.Themes,
            HeadComponent = activeStack.HeadComponent,
            ScriptsComponent = activeStack.ScriptsComponent,
        };

        if (activeStack.Themes.Count > 0 &&
            !string.IsNullOrWhiteSpace(bootstrap.Presentation.ColorScheme) &&
            !activeStack.Themes.Any(t => string.Equals(t.Token, bootstrap.Presentation.ColorScheme.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            using var bootstrapLogFactory = LoggerFactory.Create(logging => logging.AddConsole());
            bootstrapLogFactory.CreateLogger("DashSpec.HostBootstrap").LogWarning(
                "color_scheme '{Scheme}' is not in the '{Stack}' stack theme dictionary ({Words}) — rendering '{Default}' instead (presentation/render-stack/stack-choice-and-theme-token, render-stack.theme-registry-missing-impl-warns).",
                bootstrap.Presentation.ColorScheme.Trim(),
                activeStack.Name,
                string.Join(", ", activeStack.Themes.Select(t => t.Token)),
                activeStack.DefaultThemeToken);
        }

        builder.Services.AddSingleton(renderStackSettings);
        builder.Services.AddSingleton<IRenderStackSettings>(renderStackSettings);
        builder.Services.AddSingleton<IRenderStackControlsSpecification>(activeStack.Controls);

        builder.Services.AddSingleton(new DashSpecParseOptionsProvider(contributorRegistry));

        var connectorManifest = ConnectorPluginLoader.LoadManifest(dashSpecToml);
        ConnectorPluginLoader.RegisterPlugins(
            builder.Services,
            builder.Configuration,
            builder.Environment,
            connectorManifest,
            NullLogger.Instance);

        builder.Services.AddMemoryCache();
        builder.Services.AddDashSpecHostViewerPlatform();
        builder.Services.AddDashSpecHostViewerSession(uiCulture, displayTimeZone);
        builder.Services.AddSingleton<DashSpecCatalogHealthService>();
        builder.Services.AddSingleton<DevSpecReloadNotifier>();
        builder.Services.AddHttpClient();

        if (builder.Environment.IsDevelopment())
        {
            builder.Services.AddSingleton<DevSpecResolveService>();
            builder.Services.AddHostedService<DevSpecFileWatcherService>();
        }

        builder.Services.AddSingleton<IDevSpecReloadSignal>(sp =>
            new DevSpecReloadSignalAdapter(sp.GetRequiredService<DevSpecReloadNotifier>()));

        builder.Services.AddSingleton<HostExternalLinksProvider>();

        builder.Services.AddSingleton(hostDatabase);
        builder.Services.AddDashSpecHostInfrastructure();
        var hostDbPath = hostDatabase.ResolveDatabasePath(bootstrap);
        hostDatabase.EnsureDatabase(hostDbPath);

        var telemetryStore = new DashSpec.Host.Services.Telemetry.HostTelemetryStore();
        telemetryStore.InitializeDatabase(hostDbPath, reportCompiler);
        builder.Services.AddSingleton(telemetryStore);
        builder.Services.AddHostedService(sp => sp.GetRequiredService<DashSpec.Host.Services.Telemetry.HostTelemetryStore>());
        builder.Logging.AddProvider(new DashSpec.Host.Services.Telemetry.HostTelemetryLoggerProvider(telemetryStore));

        builder.Services.AddDbContext<DashSpecHostDbContext>(options =>
            options.UseWitDb($"Data Source={hostDbPath}"));
        builder.Services.AddScoped<HostSettingsService>();
        builder.Services.AddScoped<IHostSettingsStore>(sp => sp.GetRequiredService<HostSettingsService>());
        builder.Services.AddScoped<CatalogUsageService>();
        builder.Services.AddHttpContextAccessor();

        return new DashSpecHostStartup
        {
            Bootstrap = bootstrap,
            HostShell = hostShell,
            Catalog = catalog,
            CatalogState = catalogState,
            DefaultSpecPath = defaultSpecPath,
            StartupConfigPath = startupConfigPath,
            StartupRuntimeReference = startupRuntimeReference,
            DefaultSpecRelativePath = defaultSpecRelativePath,
            DefaultSpecDirectory = defaultSpecDirectory,
            UiCulture = uiCulture,
            DisplayTimeZone = displayTimeZone,
            AccessOptions = accessOptions,
            HostDatabasePath = hostDbPath,
            HostDatabase = hostDatabase,
        };
    }

    private static CultureInfo ResolveUiCulture(string? language) =>
        DashSpecCultures.Parse(
            string.IsNullOrWhiteSpace(language) ? DashSpecCultures.BootstrapDefaultName : language);
}
