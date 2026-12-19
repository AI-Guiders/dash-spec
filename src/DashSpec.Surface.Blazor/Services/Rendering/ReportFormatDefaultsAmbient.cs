using DashSpec.Execution.Runtime;

namespace DashSpec.Surface.Blazor.Services.Rendering;

/// <summary>Single Host entry point for report-level format defaults (host/host/shell-composed-view / DSCHOST002).</summary>
public sealed class ReportFormatDefaultsAmbient
{
    public void Apply(ReportFormatDefaults? defaults) =>
        LabelFormat.SetReportDefaults(defaults);

    public void Clear() =>
        LabelFormat.ClearReportDefaults();
}
