// SPDX-License-Identifier: MIT

using Robust.Shared.Random;

namespace Content.Omu.Server.Crewlet;

public sealed partial class CrewletBrainSystem
{
    private void NoticeRival(Entity<CrewletOwnerComponent> owner, EntityUid rival)
    {
        if (!_mobStateQuery.HasComp(rival)
            || !_popupQuery.TryComp(rival, out var popup)
            || popup.LastInteractTime != _timing.CurTime)
            return;

        foreach (var uid in owner.Comp.Crewlets)
        {
            if (uid == rival
                || !TryComp<CrewletBrainComponent>(uid, out var brain)
                || !brain.Active
                || !TryComp<CrewletReputationComponent>(uid, out var reputation)
                || _reputation.GetOpinion((uid, reputation), owner) < reputation.FriendlyThreshold
                || !InSight((uid, brain), owner)
                || !_random.Prob(brain.JealousChance))
                continue;

            brain.Rival = rival;
            brain.JealousUntil = popup.LastInteractTime + brain.JealousMemory;
        }
    }

    private bool WantsJealous(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var brain = ent.Comp;
        if (brain.Rival is not { } rival)
            return false;

        if (now >= brain.JealousUntil || !Present(rival))
        {
            brain.Rival = null;
            return false;
        }

        if (!IsReady(brain, CrewletActivity.Jealous, now))
            return false;

        brain.Candidate = rival;
        brain.Rival = null;
        return true;
    }

    private void RunJealous(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var brain = ent.Comp;
        switch (brain.Step)
        {
            case CrewletStep.Start:
                if (brain.Target is { } rival && Present(rival))
                    Approach(ent, rival, brain.MeleeRange, now);
                else
                    End(ent);
                return;
            case CrewletStep.Approach:
                var move = Move(ent, now);
                if (move == CrewletMove.Moving)
                    return;

                if (move != CrewletMove.Arrived || brain.Target is not { } target || !Present(target))
                {
                    End(ent);
                    return;
                }

                if (target == brain.KnownOwner)
                {
                    Interact(ent, target);
                    WaitFor(ent, brain.HugRest, now);
                    return;
                }

                brain.Step = CrewletStep.Act;
                brain.StepEnds = now + brain.StrikeTimeout;
                ShoveRival(ent, now);
                return;
            case CrewletStep.Act:
                ShoveRival(ent, now);
                return;
            case CrewletStep.Wait:
                if (now >= brain.StepEnds)
                    End(ent);
                return;
        }
    }

    private void ShoveRival(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var brain = ent.Comp;
        if (brain.Target is { } rival
            && Present(rival)
            && now < brain.StepEnds
            && DistanceTo(ent, rival) <= brain.InteractRange
            && !Strike(ent, rival, shove: true))
            return;

        if (brain.KnownOwner is not { } owner || !Present(owner))
        {
            End(ent);
            return;
        }

        brain.Target = owner;
        Approach(ent, owner, brain.MeleeRange, now);
    }
}
