using System.Reflection;
using DashSpec.Abstractions.Plugins;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>language/document/module-kinds-by-plugins: a module kind is declared with a typed result, never as object.</summary>
public sealed class ModuleKindRegistrationTests
{
    [Fact]
    public void Abstractions_declare_no_untyped_unit_kind()
    {
        var assembly = typeof(IDashSpecContributorRegistry).Assembly;

        var offenders = assembly.GetTypes()
            .Where(t => t.Name.Contains("UnitKind", StringComparison.Ordinal))
            .Select(t => t.FullName)
            .ToList();
        var registryMethods = typeof(IDashSpecContributorRegistry)
            .GetMethods()
            .Where(m => m.Name.Contains("UnitKind", StringComparison.Ordinal))
            .Select(m => m.Name)
            .ToList();

        Assert.Empty(offenders);
        Assert.Empty(registryMethods);
    }
}
