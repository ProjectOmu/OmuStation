namespace Content.Omu.Server.EscapePods;

[RegisterComponent, Access(typeof(EscapePodSystem))]
public sealed partial class EscapePodConsoleComponent : Component
{
    [DataField]
    public bool Unlocked;

    [DataField]
    public TimeSpan LaunchDelay = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long the flight takes, in seconds.
    /// </summary>
    [DataField]
    public float TravelTime = 10f;
}
