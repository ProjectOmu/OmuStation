// SPDX-License-Identifier: MIT

using Content.Shared._Omu.Skills;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Omu.Shared.Skills.Prototypes;

[Prototype]
public sealed partial class CommandSkillBonusPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;
    /// <summary>
    /// What skills trigger this type of command bonus
    /// </summary>
    [DataField]
    public HashSet<ProtoId<SkillPrototype>> CommandSkills = new();
    [DataField]
    public SortedDictionary<int, float> Modifiers = new();
    [DataField]
    public float Range = 8f;
}
