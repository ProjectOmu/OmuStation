using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Computers.PodConsole;

public abstract class SharedPodConsoleSystem : EntitySystem
{
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] protected readonly SharedPopupSystem Popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PodConsoleComponent, ActivateInWorldEvent>(OnActivation);
    }

    private void OnActivation(Entity<PodConsoleComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        if (ent.Comp.Locked || ent.Comp.Lockdown)
        {
            Popup.PopupClient(Loc.GetString("pod-locked"), ent, args.User);
            return;
        }

        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.LaunchDelay, new PodLaunchDoAfterEvent(), ent, ent, ent)
        {
            BreakOnDamage = true,
            BlockDuplicate = true,
            BreakOnMove = true,
            BreakOnWeightlessMove = true,
            MovementThreshold = 1f,
        });

        if (args.Handled)
            Popup.PopupPredicted(Loc.GetString("pod-launch-start"),
                Loc.GetString("pod-launch-start-others", ("user", Identity.Entity(args.User, EntityManager))),
                ent,
                args.User);
    }
}

[Serializable, NetSerializable]
public sealed partial class PodLaunchDoAfterEvent : SimpleDoAfterEvent;
