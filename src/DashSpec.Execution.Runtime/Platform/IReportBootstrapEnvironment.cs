namespace DashSpec.Execution.Runtime.Platform;

/// <summary>Host-provided paths for spec bootstrap (host/surface-blazor/separation-and-contract-testing).</summary>
public interface IReportBootstrapEnvironment
{
    string DefaultSpecDirectory { get; }
}
