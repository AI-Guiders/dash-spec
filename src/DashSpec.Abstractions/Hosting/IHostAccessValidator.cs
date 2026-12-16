namespace DashSpec.Abstractions.Hosting;

/// <summary>Validates the Host API key for modules that expose their own authenticated endpoints.</summary>
public interface IHostAccessValidator
{
    public const string HeaderName = "X-Api-Key";

    bool IsRequired { get; }

    bool Validate(string? provided);
}
