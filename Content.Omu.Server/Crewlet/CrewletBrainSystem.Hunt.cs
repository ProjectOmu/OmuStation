// SPDX-License-Identifier: MIT

using Content.Shared.Database;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;

namespace Content.Omu.Server.Crewlet;

public sealed partial class CrewletBrainSystem
{
    private void RunHunt(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var brain = ent.Comp;
        if (brain.Step == CrewletStep.Start)
        {
            if (!Begin(ent, PickNearest(ent, brain.Prey, CrewletPick.Prey, now), brain.MeleeRange, now))
                return;

            brain.HuntUntil = now + brain.HuntTime;
        }

        if (brain.Target is not { } prey || !Present(prey) || _container.IsEntityInContainer(prey))
        {
            End(ent);
            return;
        }

        if (brain.Step == CrewletStep.Wait)
        {
            if (now < brain.StepEnds)
                return;

            if (DistanceTo(ent, prey) <= brain.InteractRange)
                Devour(ent, prey);

            End(ent);
            return;
        }

        if (now >= brain.HuntUntil)
        {
            End(ent);
            return;
        }

        if (brain.Step == CrewletStep.Approach)
        {
            switch (Move(ent, now))
            {
                case CrewletMove.Moving:
                    return;
                case CrewletMove.Failed:
                    Fail(ent, now);
                    return;
                case CrewletMove.TimedOut:
                    End(ent);
                    return;
            }

            brain.Step = CrewletStep.Act;
        }

        if (DistanceTo(ent, prey) > brain.InteractRange)
        {
            Approach(ent, prey, brain.MeleeRange, now);
            return;
        }

        if (!_mobState.IsDead(prey))
        {
            Strike(ent, prey);
            return;
        }

        var name = Identity.Entity(ent, EntityManager);
        _popup.PopupEntity(Loc.GetString(brain.DevourStartText, ("crewlet", name), ("prey", prey)),
            ent,
            PopupType.LargeCaution);
        WaitFor(ent, brain.DevourTime, now);
    }

    private void Devour(Entity<CrewletBrainComponent> ent, EntityUid prey)
    {
        var brain = ent.Comp;
        _adminLog.Add(LogType.Action,
            LogImpact.Low,
            $"{ToPrettyString(ent):user} devoured {ToPrettyString(prey):target}");

        var name = Identity.Entity(ent, EntityManager);
        _popup.PopupEntity(Loc.GetString(brain.DevourText, ("crewlet", name), ("prey", prey)),
            ent,
            PopupType.LargeCaution);
        SpawnAtPosition(brain.DevourEffect, Transform(prey).Coordinates);
        _crewlet.DropEverything(prey);
        _hunger.ModifyHunger(ent, brain.DevourNutrition);
        QueueDel(prey);
    }
}
