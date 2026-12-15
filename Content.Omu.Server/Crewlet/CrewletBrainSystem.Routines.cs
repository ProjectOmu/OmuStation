// SPDX-License-Identifier: MIT

namespace Content.Omu.Server.Crewlet;

public sealed partial class CrewletBrainSystem
{
    private static void Link(CrewletBrainComponent brain, CrewletWatch watch)
    {
        if (brain.LastTally is { } last)
        {
            if (watch.Seen <= last.Seen)
                return;

            if (watch.Seen - last.Seen <= brain.RoutineWindow && Follows(last, watch))
                Strengthen(brain, last.Key, watch.Key);
        }

        brain.LastTally = watch;
    }

    private static bool Follows(CrewletWatch last, CrewletWatch next)
    {
        return next.Key == last.Key
            || next.Made > last.Tick
            || Touched(last, next.Target)
            || (next.Tool is { } tool && Touched(last, tool));
    }

    private static bool Touched(CrewletWatch watch, EntityUid uid)
    {
        return watch.Target == uid || watch.Tool == uid;
    }

    private static void Strengthen(CrewletBrainComponent brain, CrewletHabitKey from, CrewletHabitKey to)
    {
        var routines = brain.Routines;
        var weakest = -1;
        for (var i = 0; i < routines.Count; i++)
        {
            var routine = routines[i];
            if (routine.From == from && routine.To == to)
            {
                routines[i] = routine with { Count = routine.Count + 1 };
                return;
            }

            if (weakest < 0 || routine.Count < routines[weakest].Count)
                weakest = i;
        }

        if (routines.Count >= brain.MaxRoutines && weakest >= 0)
            routines.RemoveAt(weakest);

        routines.Add(new CrewletRoutine(from, to, 1));
    }

    private static void Forget(CrewletBrainComponent brain, CrewletHabitKey key)
    {
        brain.Routines.RemoveAll(routine => routine.From == key || routine.To == key);
    }

    private bool Continue(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var brain = ent.Comp;
        if (brain.ToolHabit is not { } from || brain.Chain >= brain.RoutineSteps)
            return false;

        var held = brain.Target is { } tool && _hands.IsHolding(ent.Owner, tool) ? tool : (EntityUid?) null;
        _toolChoices.Clear();
        Scan(ent);

        var total = 0f;
        foreach (var routine in brain.Routines)
        {
            if (routine.From != from || routine.Count < brain.RoutineLearnAfter)
                continue;

            var index = IndexOf(brain.Habits, routine.To);
            if (index >= 0 && brain.Habits[index].Learned)
                total += AddStepChoice(ent, brain.Habits[index], from, held, routine.Count, now);
        }

        _scan.Clear();
        if (TakeChoice(ent, total, now) is not { } first)
            return false;

        brain.Chain++;
        if (first == held)
        {
            SetCourse(ent, brain.ToolSpot, brain.MeleeRange, brain.MoveTimeout, now, CrewletStep.Escort);
            return true;
        }

        Release(ent);
        BeginToolUse(ent, first, now);
        return true;
    }

    private float AddStepChoice(Entity<CrewletBrainComponent> ent,
        CrewletHabit habit,
        CrewletHabitKey from,
        EntityUid? held,
        float weight,
        TimeSpan now)
    {
        var key = habit.Key;
        var revisit = key != from || key.Action == CrewletToolAction.Press;
        if (held is not { } tool || !Tooled(key) || !ToolShaped(ent.Comp, key, tool))
            return AddHabitChoice(ent, habit, weight, revisit, now);

        if (!ToolFits(ent, null, habit, tool) || (key.Ability is { } ability && !CastReady(ent.Comp, ability)))
            return 0f;

        var found = key.Action == CrewletToolAction.Self
            ? ent.Owner
            : FindToolTarget(ent, null, habit, tool, revisit, now);
        return found is { } target ? AddChoice(key.Action, weight, tool, target, key) : 0f;
    }

    private void Release(Entity<CrewletBrainComponent> ent)
    {
        if (ent.Comp.FormedTool is { } formed)
        {
            ent.Comp.FormedTool = null;
            Del(formed);
        }
        else if (HeldItem(ent) is { } item)
        {
            _hands.TryDrop(ent.Owner, item);
        }
    }
}
