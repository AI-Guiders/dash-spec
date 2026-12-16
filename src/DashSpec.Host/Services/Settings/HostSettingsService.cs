using System.Text;
using DashSpec.Abstractions.Hosting;
using DashSpec.Execution.Runtime;
using DashSpec.Host.Configuration;
using DashSpec.Host.Data;
using DashSpec.Surface.Blazor.Services.Presentation;
using Microsoft.EntityFrameworkCore;

namespace DashSpec.Host.Services.Settings;

public sealed class HostSettingsService(
    DashSpecHostDbContext db,
    DashSpecTomlRoot bootstrap,
    DashSpecAccessOptions accessOptions,
    HostPresentationSignals presentationSignals,
    IEnumerable<IHostSettingsSectionHandler> settingsSectionHandlers) : IHostSettingsStore
{
    private static readonly Lock WriteGate = new();
    private readonly IReadOnlyList<IHostSettingsSectionHandler> _settingsSectionHandlers = settingsSectionHandlers.ToArray();

    public IReadOnlyDictionary<string, string> GetSection(string section)
    {
        lock (WriteGate)
        {
            return db.HostSettings.AsNoTracking()
                .Where(x => x.Section == section)
                .ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase);
        }
    }

    public bool HasSecret(string section, string key)
    {
        lock (WriteGate)
        {
            return db.HostSettings.AsNoTracking()
                .Any(x => x.Section == section && x.Key == key && x.Value.Length > 0);
        }
    }

    public void Upsert(string section, string key, string value, string? updatedBy = "control-center")
    {
        section = section.Trim();
        key = key.Trim();
        if (string.Equals(section, HostSettingsSections.SectionPresentation, StringComparison.OrdinalIgnoreCase)
            && string.Equals(key, HostSettingsSections.KeyLanguage, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(value))
        {
            value = DashSpecCultures.NormalizeStoredLanguage(value);
        }

        lock (WriteGate)
        {
            var row = db.HostSettings.FirstOrDefault(x => x.Section == section && x.Key == key);
            if (row is null)
            {
                db.HostSettings.Add(new HostSettingEntity
                {
                    Section = section,
                    Key = key,
                    Value = value,
                    UpdatedAt = DateTimeOffset.UtcNow,
                    UpdatedBy = updatedBy,
                });
            }
            else
            {
                row.Value = value;
                row.UpdatedAt = DateTimeOffset.UtcNow;
                row.UpdatedBy = updatedBy;
            }

            db.SaveChanges();
        }
        ApplyLive(section, key, value);
    }

    /// <summary>Empty incoming secret keeps existing value.</summary>
    public void UpsertSecret(string section, string key, string? incoming, string? updatedBy = "control-center")
    {
        if (string.IsNullOrWhiteSpace(incoming))
        {
            return;
        }

        Upsert(section, key, incoming.Trim(), updatedBy);
    }

    public string ExportTomlFragment()
    {
        var rows = db.HostSettings.AsNoTracking().ToList();
        var sb = new StringBuilder();
        sb.AppendLine("# DashSpec Host settings export (WitDB)");
        WriteAccessSection(sb, rows);
        foreach (var handler in _settingsSectionHandlers.OrderBy(x => x.SectionId, StringComparer.OrdinalIgnoreCase))
        {
            var values = rows
                .Where(row => string.Equals(row.Section, handler.SectionId, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(row => row.Key, row => row.Value, StringComparer.OrdinalIgnoreCase);
            sb.Append(handler.ExportTomlSection(values));
        }

        return sb.ToString();
    }

    private void ApplyLive(string section, string key, string value)
    {
        if (string.Equals(section, HostSettingsSections.SectionAccess, StringComparison.OrdinalIgnoreCase)
            && string.Equals(key, "api_key", StringComparison.OrdinalIgnoreCase))
        {
            bootstrap.Access.ApiKey = value;
            accessOptions.ApiKey = value;
            return;
        }

        if (string.Equals(section, HostSettingsSections.SectionPresentation, StringComparison.OrdinalIgnoreCase))
        {
            ApplyPresentationLive(key, value);
            return;
        }

        foreach (var handler in _settingsSectionHandlers)
        {
            if (string.Equals(handler.SectionId, section, StringComparison.OrdinalIgnoreCase))
            {
                handler.Apply(key, value);
                return;
            }
        }
    }

    private void ApplyPresentationLive(string key, string value)
    {
        var presentation = bootstrap.Presentation;
        if (string.Equals(key, HostSettingsSections.KeyLargeFieldFilterLayout, StringComparison.OrdinalIgnoreCase))
        {
            presentation.LargeFieldFilterLayout = FilterLargeListOptions.Normalize(value);
            presentationSignals.NotifyChanged();
            return;
        }

        if (string.Equals(key, HostSettingsSections.KeyLanguage, StringComparison.OrdinalIgnoreCase))
        {
            presentation.Language = string.IsNullOrWhiteSpace(value)
                ? DashSpecCultures.BootstrapDefaultName
                : DashSpecCultures.NormalizeStoredLanguage(value);
            presentationSignals.NotifyChanged();
            return;
        }

        if (string.Equals(key, HostSettingsSections.KeyColorScheme, StringComparison.OrdinalIgnoreCase))
        {
            presentation.ColorScheme = string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : value.Trim().ToLowerInvariant();
            presentationSignals.NotifyChanged();
        }
    }

    private static void WriteAccessSection(StringBuilder sb, List<HostSettingEntity> rows)
    {
        var apiKey = rows.FirstOrDefault(row =>
            string.Equals(row.Section, HostSettingsSections.SectionAccess, StringComparison.OrdinalIgnoreCase)
            && string.Equals(row.Key, "api_key", StringComparison.OrdinalIgnoreCase));
        if (apiKey is null)
        {
            return;
        }

        sb.AppendLine();
        sb.AppendLine("[access]");
        sb.AppendLine("api_key = \"***\"");
    }
}
