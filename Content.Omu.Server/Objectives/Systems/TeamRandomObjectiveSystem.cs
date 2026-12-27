using Content.Server.Antag;
using Content.Omu.Server.Objectives.Components;
using Content.Server.Mind;
using Robust.Shared.Random;
using Content.Shared.Random.Helpers;


namespace Content.Omu.Server.Objectives.Systems;

public sealed class TeamRandomObjectiveSystem : EntitySystem
{
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly MindSystem _mind = default!;
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TeamRandomObjectiveComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<TeamRandomObjectiveComponent, AfterAntagEntitySelectedEvent>(OnAntagSelected);
    }

    private void OnStartup(EntityUid uid, TeamRandomObjectiveComponent component, ComponentStartup args)
    {
        var objectives = component.Objectives;

        if (objectives.Count == 0)
        {
            Log.Debug($"No objectives set on {ToPrettyString(uid):rule}");
            return;
        }

        component.Objective = _random.Pick(objectives);
    }

    private void OnAntagSelected(EntityUid uid, TeamRandomObjectiveComponent component, ref AfterAntagEntitySelectedEvent args)
    {
        if (component.Objective == null)
        {
            Log.Debug($"No objective set on {ToPrettyString(uid):rule}");
            return;
        }

        if (!_mind.TryGetMind(args.Session, out var mindId, out var mind))
            return;

        _mind.TryAddObjective(mindId, mind, component.Objective);
    }

}
