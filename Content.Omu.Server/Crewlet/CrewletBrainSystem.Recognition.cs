// SPDX-License-Identifier: MIT

using Content.Shared.Chat;
using Content.Shared.IdentityManagement;
using Robust.Shared.Random;

namespace Content.Omu.Server.Crewlet;

public sealed partial class CrewletBrainSystem
{
    private bool Recognizes(Entity<CrewletBrainComponent> ent, EntityUid person, TimeSpan now)
    {
        return _crewletQuery.TryComp(ent, out var crewlet)
            && crewlet.Template == person
            && person != ent.Comp.KnownOwner
            && IsReady(ent.Comp, CrewletActivity.Recognize, now)
            && Name(Identity.Entity(person, EntityManager, ent)) == Name(person)
            && _random.Prob(ent.Comp.RecognizeChance);
    }

    private bool WantsRecognize(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var brain = ent.Comp;
        if (brain.RecognizeCandidate is not { } host || !IsReady(brain, CrewletActivity.Recognize, now))
            return false;

        brain.RecognizeCandidate = null;
        if (!Present(host) || !_mobState.IsAlive(host) || !InSight(ent, host))
            return false;

        brain.Candidate = host;
        return true;
    }

    private void RunRecognize(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var brain = ent.Comp;
        if (brain.Target is not { } host || !Present(host))
        {
            End(ent);
            return;
        }

        _rotate.TryFaceCoordinates(ent, _transform.GetWorldPosition(host));
        if (brain.Step == CrewletStep.Wait && now < brain.StepEnds)
            return;

        var name = Identity.Name(host, EntityManager, ent);
        var line = brain.Count switch
        {
            0 => Loc.GetString(brain.RecognizeStare, ("name", name)),
            1 => Loc.GetString(brain.RecognizeSelf, ("crewlet", ent.Owner)),
            2 => Loc.GetString(_random.Pick(_proto.Index(brain.RecognizeLines).Values),
                ("name", name),
                ("crewlet", ent.Owner)),
            _ => null,
        };

        if (line == null)
        {
            End(ent);
            return;
        }

        _chat.TrySendInGameICMessage(ent, line, InGameICChatType.Emote, false);
        brain.Count++;
        WaitFor(ent, _random.Next(brain.MinStareTime, brain.MaxStareTime), now);
    }
}
