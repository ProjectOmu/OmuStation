using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Omu.Shared.EscapePods;

[Serializable, NetSerializable]
public sealed partial class EscapePodLaunchDoAfterEvent : SimpleDoAfterEvent;
