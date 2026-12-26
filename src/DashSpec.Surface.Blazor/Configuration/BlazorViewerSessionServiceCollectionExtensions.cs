using DashSpec.Abstractions.Connectors;
using System.Globalization;
using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viz;
using DashSpec.Execution.Runtime;
using DashSpec.Surface.Blazor.Commands;
using DashSpec.Surface.Blazor.Services;
using DashSpec.Surface.Blazor.Services.Localization;
using DashSpec.Surface.Blazor.Services.Presentation;
using DashSpec.Surface.Blazor.Services.Diagnostics;
using DashSpec.Surface.Blazor.Services.Rendering;
using DashSpec.Viz.Platform;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DashSpec.Surface.Blazor.Configuration;

/// <summary>Viewer session + UI services (viewer-migration-checklist, step B3.3). Host registers platform adapters separately.</summary>
public static class BlazorViewerSessionServiceCollectionExtensions
{
    public static IServiceCollection AddDashSpecBlazorViewerSession(
        this IServiceCollection services,
        CultureInfo uiCulture,
        TimeZoneInfo displayTimeZone)
    {
        services.AddSingleton<LoadTrace>();
        services.AddScoped<ICardCellDrillState, CardCellDrillState>();
        services.AddScoped<ICardFoldState, CardFoldState>();
        services.AddSingleton<ReportFormatDefaultsAmbient>();
        services.AddScoped<ICardRenderer, CardRenderService>();
        services.AddScoped<IDashboardSession, DashboardSessionService>();
        services.AddScoped<DashboardFilterUiState>();
        services.AddScoped<CardLocalFilterUiStore>();
        services.AddScoped<IViewerCookieWriter, JsViewerCookieWriter>();
        services.AddScoped<ViewerPreferencesShare>();
        services.AddScoped<ViewerPropertyAvailabilityShare>();
        services.AddScoped(sp =>
            sp.GetRequiredService<ViewerPropertyAvailabilityShare>().Shared ?? new ViewerPropertyAvailability());
        services.AddScoped<CardPreviewMode>();
        services.AddScoped(sp =>
        {
            if (sp.GetRequiredService<ViewerPreferencesShare>().Shared is { } shared)
            {
                return shared;
            }

            var registry = sp.GetRequiredService<IDashSpecContributorRegistry>();
            var preferences = new ViewerPreferences(registry.ViewerProperties, sp.GetRequiredService<IViewerCookieWriter>());
            var cookies = sp.GetService<IHttpContextAccessor>()?.HttpContext?.Request.Cookies;
            if (cookies is not null)
            {
                preferences.Seed(cookies);
            }

            return preferences;
        });
        services.AddScoped<IDataSink>(sp => new ViewerLayerSink(sp.GetRequiredService<ViewerPreferences>()));
        services.AddScoped<DataSinkRegistry>();
        services.AddScoped<CardRowReader>();
        services.AddScoped<IDashboardCultureAmbient>(_ =>
            new DashboardCultureAmbient(uiCulture, displayTimeZone));
        services.AddScoped<DashboardLocalizer>();
        services.TryAddScoped<ICommandTargetHighlighter, NullCommandTargetHighlighter>();
        services.AddScoped<DashboardRefreshCoordinator>();
        services.AddScoped<DashboardHostCommandCoordinator>();
        services.AddScoped<DashboardPageController>();
        return services;
    }
}
