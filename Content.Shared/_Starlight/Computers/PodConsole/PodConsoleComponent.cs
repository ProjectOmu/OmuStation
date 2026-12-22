using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Computers.PodConsole;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PodConsoleComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Locked = true;

    // from the alert level, separate so pods go back to how they were once it's over
    [DataField, AutoNetworkedField]
    public bool Lockdown;

    [DataField]
    public TimeSpan LaunchDelay = TimeSpan.FromSeconds(10);
}
