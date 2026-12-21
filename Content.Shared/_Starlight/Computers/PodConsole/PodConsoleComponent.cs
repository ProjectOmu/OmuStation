using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Computers.PodConsole;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PodConsoleComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Locked = true;

    [DataField]
    public TimeSpan LaunchDelay = TimeSpan.FromSeconds(10);
}
