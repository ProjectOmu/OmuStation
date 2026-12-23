namespace Content.Omu.Common.EscapePods;

/// <summary>
/// Raised on an escape pod that is leaving together with the evac shuttle.
/// </summary>
[ByRefEvent]
public readonly record struct EscapePodEvacEvent(float TravelTime);
