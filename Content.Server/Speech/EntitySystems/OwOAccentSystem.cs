// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Speech.Components;
using Content.Shared.Speech;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Random;

namespace Content.Server.Speech.EntitySystems
{
    public sealed class OwOAccentSystem : EntitySystem
    {
        [Dependency] private readonly IRobustRandom _random = default!;

    private static readonly IReadOnlyList<string> Faces = new List<string>{
        " (•`ω´•)", " ;;w;;", " owo", " UwU", " >w<", " ^w^"
    }.AsReadOnly();

    private static readonly IReadOnlyDictionary<string, string> SpecialWords = new Dictionary<string, string>()
    {
        { "you", "wu" },
    };

    public override string Accentuate(string message, Entity<OwOAccentComponent>? ent = null)
    {
        foreach (var (word, repl) in SpecialWords)
        {
            SubscribeLocalEvent<OwOAccentComponent, AccentGetEvent>(OnAccent);
            SubscribeLocalEvent<OwOAccentComponent, StatusEffectRelayedEvent<AccentGetEvent>>(OnAccentRelayed);
        }

        return message.Replace("!", _random.Pick(Faces))
            .Replace("r", "w").Replace("R", "W")
            .Replace("l", "w").Replace("L", "W");
    }
}
