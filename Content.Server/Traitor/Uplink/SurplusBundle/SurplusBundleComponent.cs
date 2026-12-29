using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Server.Traitor.Uplink.SurplusBundle;

/// <summary>
///     Fill crate with a random uplink items.
/// </summary>
[RegisterComponent]
public sealed partial class SurplusBundleComponent : Component
{
    /// <summary>
    ///     Total price of all content inside bundle.
    /// </summary>
    [DataField]
    public int TotalPrice = 20;

    // omu start
    /// <summary>
    ///     Items to exclude from the bundle.
    /// </summary>
    [DataField]
    public List<EntProtoId>? Blacklist;
    // omu end
}
