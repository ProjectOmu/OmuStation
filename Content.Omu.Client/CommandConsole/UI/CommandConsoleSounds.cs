// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Omu.Client.CommandConsole.UI;

internal static class CommandConsoleSounds
{
    private const string Folder = "/Audio/_Omu/Effects/CommandConsole";

    public static readonly SoundSpecifier Key = new SoundPathSpecifier("/Audio/Machines/quickbeep.ogg");
    public static readonly SoundSpecifier Cover = new SoundPathSpecifier("/Audio/Machines/button.ogg");
    public static readonly SoundSpecifier Dial =
        new SoundPathSpecifier("/Audio/Machines/machine_switch.ogg", AudioParams.Default.WithVolume(-2f));
    public static readonly SoundSpecifier Deny = new SoundPathSpecifier("/Audio/Machines/custom_deny.ogg");
    public static readonly SoundSpecifier Push = new SoundPathSpecifier($"{Folder}/button_press.ogg");
    public static readonly SoundSpecifier Flip = new SoundPathSpecifier($"{Folder}/switch_button.ogg");
    public static readonly SoundSpecifier Lockout = new SoundPathSpecifier($"{Folder}/warning_beep.ogg");

    public static readonly SoundSpecifier[] FlapClatter =
    [
        new SoundPathSpecifier($"{Folder}/flap_clatter_1.ogg"),
        new SoundPathSpecifier($"{Folder}/flap_clatter_2.ogg"),
        new SoundPathSpecifier($"{Folder}/flap_clatter_3.ogg"),
        new SoundPathSpecifier($"{Folder}/flap_clatter_4.ogg"),
    ];

    public static readonly (SoundSpecifier Down, SoundSpecifier Up) PagePress = Press(1);
    public static readonly (SoundSpecifier Down, SoundSpecifier Up) TogglePress = Press(2);
    public static readonly (SoundSpecifier Down, SoundSpecifier Up) TransmitPress = Press(3);
    public static readonly (SoundSpecifier Down, SoundSpecifier Up) KeyPress = Press(4);

    private static TimeSpan _refusalUntil;

    public static void Play(SoundSpecifier sound)
    {
        IoCManager.Resolve<IEntityManager>().System<SharedAudioSystem>().PlayGlobal(sound, Filter.Local(), false);
    }

    public static void PlayRefusal(SoundSpecifier sound)
    {
        var now = IoCManager.Resolve<IGameTiming>().RealTime;
        if (now < _refusalUntil)
            return;

        var audio = IoCManager.Resolve<IEntityManager>().System<SharedAudioSystem>();
        audio.PlayGlobal(sound, Filter.Local(), false);
        _refusalUntil = now + audio.GetAudioLength(audio.ResolveSound(sound));
    }

    private static (SoundSpecifier Down, SoundSpecifier Up) Press(int number)
    {
        return (new SoundPathSpecifier($"{Folder}/key_press_{number}_down.ogg"),
            new SoundPathSpecifier($"{Folder}/key_press_{number}_up.ogg"));
    }
}
