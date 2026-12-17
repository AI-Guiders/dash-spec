using DashSpec.Abstractions.Viz;

namespace DashSpec.Composition.Plugins;

/// <summary>
/// Renderer resolution (ADR-0112, dash/presentation/renderer-resolution): the author never picks
/// a renderer. The host renderer is the plugin named like the active stack; it and every other
/// renderer declare their own families, and the host renderer declares what it hands to guests.
/// Every inconsistency (unknown stack, host renderer or guest missing from the bundle, a family
/// with two candidates) fails at construction — at host start, not when a card renders.
/// </summary>
public sealed class VizPluginRegistry
{
    private readonly IReadOnlyDictionary<string, IVizPlugin> _byId;
    private readonly IVizPlugin _host;
    private readonly IReadOnlyDictionary<string, string> _familyOwners;

    public VizPluginRegistry(
        IEnumerable<IVizPlugin> plugins,
        IEnumerable<IRenderStack> stacks,
        IRenderStackSettings settings)
    {
        _byId = plugins.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);

        var stackName = settings.HostStack?.Trim() ?? string.Empty;
        var stackList = stacks.ToList();
        var stack = stackList.FirstOrDefault(s => string.Equals(s.Name, stackName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException(
                $"Render stack '{stackName}' is not registered. Registered stacks: {Join(stackList.Select(s => s.Name))}.");

        _host = _byId.TryGetValue(stack.Name, out var host)
            ? host
            : throw new InvalidOperationException(
                $"The '{stack.Name}' stack has no host renderer: no renderer with id '{stack.Name}' is in the bundle. " +
                $"Renderers in the bundle: {Join(_byId.Keys)}.");

        foreach (var (kind, guest) in _host.KindDelegations)
        {
            RequireInBundle(guest, $"'{_host.Id}' delegation of kind '{kind}'");
        }

        foreach (var (family, guest) in _host.FamilyDelegations)
        {
            RequireInBundle(guest, $"'{_host.Id}' delegation of family '{family}'");
        }

        _familyOwners = ResolveFamilyOwners();
    }

    /// <summary>Families some renderer in the bundle declares.</summary>
    public IReadOnlyCollection<string> DeclaredFamilies =>
        _byId.Values.SelectMany(p => p.Families).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToList();

    public string Resolve(string family, string? kindId)
    {
        if (!string.IsNullOrWhiteSpace(kindId) && _host.KindDelegations.TryGetValue(kindId.Trim(), out var kindGuest))
        {
            return kindGuest;
        }

        if (_familyOwners.TryGetValue(family, out var owner))
        {
            return owner;
        }

        throw new InvalidOperationException(
            $"No renderer draws data family '{family}'. Declared families: {Join(DeclaredFamilies)}.");
    }

    private Dictionary<string, string> ResolveFamilyOwners()
    {
        var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (family, guest) in _host.FamilyDelegations)
        {
            owners[family] = guest;
        }

        var declarers = _byId.Values
            .SelectMany(p => p.Families.Select(f => (Family: f, Plugin: p.Id)))
            .GroupBy(x => x.Family, StringComparer.OrdinalIgnoreCase);

        foreach (var group in declarers)
        {
            if (owners.ContainsKey(group.Key))
            {
                continue;
            }

            var ids = group.Select(x => x.Plugin).ToList();
            if (ids.Contains(_host.Id, StringComparer.OrdinalIgnoreCase))
            {
                owners[group.Key] = _host.Id;
            }
            else if (ids.Count == 1)
            {
                owners[group.Key] = ids[0];
            }
            else
            {
                throw new InvalidOperationException(
                    $"Data family '{group.Key}' is declared by several renderers ({Join(ids)}) and the host " +
                    $"renderer '{_host.Id}' neither draws it nor delegates it. Delegate it in '{_host.Id}' (FamilyDelegations).");
            }
        }

        return owners;
    }

    private void RequireInBundle(string pluginId, string role)
    {
        if (!_byId.ContainsKey(pluginId))
        {
            throw new InvalidOperationException(
                $"Renderer '{pluginId}' ({role}) is not in the bundle. Renderers in the bundle: {Join(_byId.Keys)}.");
        }
    }

    private static string Join(IEnumerable<string> items) => string.Join(", ", items.Order(StringComparer.OrdinalIgnoreCase));
}