// SPDX-License-Identifier: MIT

namespace Content.Omu.Shared.Skills.Components;

[RegisterComponent]
public sealed partial class SkillHyperspecialisationTraitComponent : Component
{
    /// <summary>
    /// Increase for speciality
    /// </summary>
    [DataField]
    public int Specialty = 1;
    /// <summary>
    /// Decrease for other
    /// </summary>
    [DataField]
    public int Other = -1;
}
