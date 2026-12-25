// SPDX-License-Identifier: MIT

using Content.Shared._Omu.Skills;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Omu.Shared.Skills.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class SkillRequirementComponent : BaseSkillModifierComponent
{
    [DataField]
    public ProtoId<SkillPrototype>? RequiredSkill;

    [DataField]
    public int RequiredLevel = 1;
    /// <summary>
    /// Hides the examin text of:
    /// - current sppeed is X
    /// Does NOT hide the examin texht of:
    /// - reference SL
    /// - scaling Skill
    /// </summary>
    [DataField]
    public bool HideExamine;
}
