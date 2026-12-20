// SPDX-License-Identifier: MIT

using Content.Omu.Shared.ArmWrestling;
using Robust.Shared.Player;

namespace Content.Omu.Server.ArmWrestling;

public sealed class ArmWrestlingSystem : SharedArmWrestlingSystem
{
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        using var query = EntityQueryEnumerator<ArmWrestlingTableComponent>();
        while (query.MoveNext(out var uid, out var table))
        {
            for (var side = 0; side < table.Sides.Count; side++)
            {
                if (table.Sides[side].Wrestler is not { } net)
                    continue;

                if (TryGetEntity(net, out var wrestler)
                    && CanWrestle(wrestler.Value)
                    && SideOf(uid, wrestler.Value) == side)
                {
                    continue;
                }

                if (wrestler != null && !HasComp<ActorComponent>(wrestler.Value))
                    Leave((uid, table), side, null);
                else
                    Drop((uid, table), side, null);

                break;
            }

            if (table.RoundStart != null)
                Referee((uid, table));
        }
    }

    private void Referee(Entity<ArmWrestlingTableComponent> ent)
    {
        var west = ent.Comp.Sides[West].Finished;
        var east = ent.Comp.Sides[East].Finished;
        if (west == null && east == null)
            return;

        if ((west == null || east == null) && Timing.CurTime < (west ?? east) + ent.Comp.LateInputGrace)
            return;

        WinRound(ent, east == null || west <= east ? West : East);
    }

    private void WinRound(Entity<ArmWrestlingTableComponent> ent, int side)
    {
        var table = ent.Comp;
        var push = table.Push + table.PushGrowth * (table.Round - 1);
        table.Balance = Math.Clamp(table.Balance + (side == East ? push : -push), -1f, 1f);
        if (MathF.Abs(table.Balance) >= 1f)
        {
            Finish(ent, side, null, "arm-wrestling-win");
            return;
        }

        Audio.PlayPvs(table.RoundSound, ent);
        table.Round++;
        table.RoundStart = Timing.CurTime + table.RoundPause;
        for (var index = 0; index < table.Sides.Count; index++)
        {
            table.Sides[index] = table.Sides[index] with { Progress = 0, Finished = null };
        }

        Dirty(ent);
    }
}
