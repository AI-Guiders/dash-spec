namespace DashSpec.Modeling.Parse.Layout

/// <summary>
/// Host default grid bridge (presentation/layout/assembled-slot-plane, slot-plane.shell-is-a-grid-from-host-module): the host registers its embedded <c>host.ds</c>
/// grid drawing as the default for documents that draw no grid of their own. No registration
/// and no drawn grid — loud (<see cref="LayoutModuleParser.defaultGrid"/>); there is no silent code default.
/// </summary>
module GridDefaultBridge =

    let mutable Default: LayoutDefinition option = None
