// SPDX-License-Identifier: MIT

namespace Content.Omu.Server.Crewlet;

public sealed partial class CrewletBrainSystem
{
    private float AddMixupChoice(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var brain = ent.Comp;
        if (PickDonor(brain.Habits, Tooled) is not { } tool || PickDonor(brain.Habits, Aimed) is not { } target)
            return 0f;

        var key = new CrewletHabitKey(CrewletToolAction.Use,
            tool.Key.Tool,
            target.Key.Target,
            null,
            null,
            target.Key.Group,
            tool.Key.ToolGroup,
            null);
        if (IndexOf(brain.Habits, key) >= 0)
            return 0f;

        var mixup = target with { Key = key, ToolState = tool.ToolState, Form = tool.Form, Phrase = null };
        brain.Mixup = mixup;
        return AddHabitChoice(ent, mixup, HabitWeight(brain, mixup), false, now);
    }

    private CrewletHabit? PickDonor(List<CrewletHabit> habits, Func<CrewletHabitKey, bool> donates)
    {
        CrewletHabit? picked = null;
        var seen = 0;
        foreach (var habit in habits)
        {
            if (!habit.Learned || !donates(habit.Key))
                continue;

            seen++;
            if (_random.Next(seen) == 0)
                picked = habit;
        }

        return picked;
    }

    private static bool Aimed(CrewletHabitKey key)
    {
        if (key.Target == null && key.Group == null)
            return false;

        return key.Action is CrewletToolAction.Use or CrewletToolAction.Hand or CrewletToolAction.Activate
            or CrewletToolAction.Verb;
    }
}
