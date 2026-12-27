// SPDX-License-Identifier: MIT

using Content.Shared.Movement.Components;
using Content.Shared.Stunnable;
using Robust.Shared.Random;

namespace Content.Omu.Server.Crewlet;

public sealed partial class CrewletBrainSystem
{
    private void MatchGait(Entity<CrewletBrainComponent> ent)
    {
        var brain = ent.Comp;
        var walking = brain.Activity == CrewletActivity.KeepAway
            || (brain.Activity != CrewletActivity.Jealous
                && brain.OwnerDistance <= brain.CatchUpRange
                && TryComp<InputMoverComponent>(brain.KnownOwner, out var mover)
                && !mover.Sprinting);

        SetWalking(ent, walking);
    }

    private bool WantsShadow(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var brain = ent.Comp;
        if (!brain.Scanned || !IsReady(brain, CrewletActivity.Shadow, now))
            return false;

        var goal = OwnerPosture(ent) switch
        {
            CrewletPosture.None => null,
            CrewletPosture.Sit => PickSeat(ent, now),
            _ => brain.KnownOwner is { } owner && InSight(ent, owner) ? owner : null,
        };

        if (goal is not { } chosen)
            return false;

        brain.Candidate = chosen;
        return true;
    }

    private CrewletPosture OwnerPosture(Entity<CrewletBrainComponent> ent)
    {
        var brain = ent.Comp;
        if (brain.KnownOwner is not { } owner
            || brain.OwnerDistance > brain.CatchUpRange
            || !_mobState.IsAlive(owner))
            return CrewletPosture.None;

        if (_sleepingQuery.HasComp(owner))
            return CrewletPosture.Sleep;

        if (TryComp<KnockedDownComponent>(owner, out var down) && !down.AutoStand)
            return CrewletPosture.Lie;

        return _buckle.IsBuckled(owner) ? CrewletPosture.Sit : CrewletPosture.None;
    }

    private void RunShadow(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var brain = ent.Comp;
        var posture = OwnerPosture(ent);
        if (posture == CrewletPosture.None || (brain.Step != CrewletStep.Start && posture != brain.Posture))
        {
            End(ent);
            return;
        }

        switch (brain.Step)
        {
            case CrewletStep.Start:
                if (brain.Target is not { } goal || !Present(goal))
                {
                    Fail(ent, now);
                    return;
                }

                brain.Posture = posture;
                Approach(ent, goal, posture == CrewletPosture.Sit ? brain.MeleeRange : brain.FollowCloseRange, now);
                return;
            case CrewletStep.Approach:
                var move = Move(ent, now);
                if (move == CrewletMove.Moving)
                    return;

                if (move != CrewletMove.Arrived)
                {
                    Fail(ent, now);
                    return;
                }

                WaitFor(ent, _random.Next(brain.MinShadowDelay, brain.MaxShadowDelay), now);
                return;
            case CrewletStep.Wait:
                if (now < brain.StepEnds)
                    return;

                if (!Adopt(ent, posture))
                {
                    Fail(ent, now);
                    return;
                }

                brain.Step = CrewletStep.Act;
                return;
            case CrewletStep.Act:
                if (!Keeping(ent, posture))
                    Fail(ent, now);
                return;
        }
    }

    private EntityUid? PickSeat(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var brain = ent.Comp;
        if (brain.KnownOwner is not { } owner)
            return null;

        EntityUid? best = null;
        var bestDistance = brain.FollowRange;
        foreach (var seat in brain.Seats)
        {
            if (!IsCandidate(ent, seat, CrewletPick.Seat, now)
                || (_strapQuery.TryComp(seat, out var strap) && strap.BuckledEntities.Count > 0))
                continue;

            var distance = DistanceTo(owner, seat);
            if (distance >= bestDistance)
                continue;

            best = seat;
            bestDistance = distance;
        }

        return best is { } chosen && InSight(ent, chosen) ? chosen : null;
    }

    private bool Adopt(Entity<CrewletBrainComponent> ent, CrewletPosture posture)
    {
        switch (posture)
        {
            case CrewletPosture.Sit:
                if (ent.Comp.Target is { } seat && Present(seat))
                    Interact(ent, seat);

                return _buckle.IsBuckled(ent);
            case CrewletPosture.Lie:
                return _stun.TryCrawling(ent.Owner, autoStand: false, drop: false);
            default:
                return _sleeping.TrySleeping(ent.Owner);
        }
    }

    private bool Keeping(EntityUid uid, CrewletPosture posture)
    {
        return posture switch
        {
            CrewletPosture.Sit => _buckle.IsBuckled(uid),
            CrewletPosture.Lie => HasComp<KnockedDownComponent>(uid),
            _ => _sleepingQuery.HasComp(uid),
        };
    }

    private void Rise(Entity<CrewletBrainComponent> ent)
    {
        switch (ent.Comp.Posture)
        {
            case CrewletPosture.Sit:
                _buckle.TryUnbuckle(ent.Owner, ent, popup: false);
                break;
            case CrewletPosture.Lie:
                _stun.SetAutoStand(ent.Owner, true);
                break;
            case CrewletPosture.Sleep:
                _sleeping.TryWaking(ent.Owner);
                break;
        }
    }
}
