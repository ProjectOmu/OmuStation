using Content.Shared.Objectives.Components;
using Content.Omu.Server.Objectives.Systems;
using Robust.Shared.Prototypes;

namespace Content.Omu.Server.Objectives.Components;

/// <summary>
/// Component that shares a random objective and distributes it to selected antagonists.
/// </summary>
[RegisterComponent, Access(typeof(TeamRandomObjectiveSystem))]
public sealed partial class TeamRandomObjectiveComponent : Component
{
    /// <summary>
    /// The objective chosen for the team.
    /// </summary>
    [DataField]
    public EntProtoId<ObjectiveComponent>? Objective = null;

    /// <summary>
    /// A list of objectives that will be randomly selected from.
    /// </summary>

    [DataField(required: true)]
    public List<EntProtoId<ObjectiveComponent>> Objectives;
}
