using Content.Goobstation.Common.Religion;
using Content.Goobstation.Shared.Wraith.Components;
using Content.Shared.Examine;
using Content.Shared.Ghost;
using Content.Shared.Mobs.Systems;

namespace Content.Omu.Shared.Wraith.Systems;

public sealed partial class WraithAbsorbableSystem : EntitySystem
{
    [Dependency] private readonly MobStateSystem _mobState = default!;
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WraithAbsorbableComponent, ExaminedEvent>(OnExamined);
    }

    private void OnExamined(Entity<WraithAbsorbableComponent> ent, ref ExaminedEvent args)
    {
        if (!ent.Comp.Absorbed)
            return;
        if (!args.IsInDetailsRange)
            return;
        if (!_mobState.IsDead(args.Examined))
            return;
        // only Ghosts, Wraith, and the Chaplain can see if a body has been absorbed.
        if (HasComp<GhostComponent>(args.Examiner) || HasComp<WraithComponent>(args.Examiner) || HasComp<BibleUserComponent>(args.Examiner))
            args.PushMarkup(Loc.GetString("wraith-absorbed-corpse-examined"));
    }

}
