using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    ///     Should we skip admins with AdminFlags.Maintainer when updating the panic bunker?
    /// </summary>
    public static readonly CVarDef<bool>
        PanicBunkerSkipMaintainersForCount = CVarDef.Create("game.panic_bunker.omu_skip_maints_for_count", true, CVar.SERVER);
}
