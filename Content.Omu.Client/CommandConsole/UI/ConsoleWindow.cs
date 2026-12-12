// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Omu.Shared.CommandConsole;
using Content.Shared.Power.EntitySystems;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Timing;

namespace Content.Omu.Client.CommandConsole.UI;

[Virtual]
public class ConsoleWindow : BaseWindow
{
    private const float HeaderHeight = 40f;
    private const float WarpFade = 12f;
    private const float WobbleSeconds = 0.6f;
    private const float WobbleSettle = 4.5f;
    private const float WobbleTail = 0.15f;
    private const float ScreenSeedStep = 0.381966f;

    private readonly EngravedLabel _title = new()
    {
        FontSize = 10,
        Tracking = 0.18f,
        VerticalAlignment = VAlignment.Center,
    };

    [Dependency] private readonly IEntityManager _entities = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private readonly Control _badge;
    private readonly Control _blocker = new() { MouseFilter = MouseFilterMode.Stop, Visible = false };
    private readonly List<CrtScreen> _screens = new();
    private bool _powered = true;
    private float? _warp;

    public ConsoleWindow()
    {
        IoCManager.InjectDependencies(this);
        MouseFilter = MouseFilterMode.Stop;

        var close = new ConsoleKey
        {
            Small = true,
            Lamp = false,
            Tone = ConsoleKeyTone.Red,
            Text = Loc.GetString("command-console-close"),
        };
        close.OnPressed += _ => Close();

        _badge = new PanelContainer
        {
            StyleClasses = { CommandConsoleSheetlet.StyleClassWell },
            VerticalAlignment = VAlignment.Center,
            Children =
            {
                new EngravedLabel
                {
                    Text = Loc.GetString("command-console-badge"),
                    Gold = true,
                    Tracking = 0.16f,
                },
            },
        };

        var contents = new Control { VerticalExpand = true };

        AddChild(new PanelContainer { StyleClasses = { "BackgroundPanel" } });
        AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Children =
            {
                new PanelContainer
                {
                    StyleClasses = { CommandConsoleSheetlet.StyleClassPlate },
                    SetHeight = HeaderHeight,
                    Children =
                    {
                        new BoxContainer
                        {
                            Orientation = BoxContainer.LayoutOrientation.Horizontal,
                            SeparationOverride = 12,
                            Margin = new Thickness(8, 0, 4, 0),
                            Children = { _badge, _title, new Control { HorizontalExpand = true }, close },
                        },
                    },
                },
                new Control { VerticalExpand = true, Children = { contents, _blocker } },
            },
        });

        XamlChildren = contents.Children;
    }

    public string? Title
    {
        get => _title.Text;
        set => _title.Text = value?.ToUpperInvariant() ?? string.Empty;
    }

    public bool Badge
    {
        set => _badge.Visible = value;
    }

    public EntityUid Console { get; set; }

    public event Action? OnDegauss;

    protected void DegaussWith(params SquareKey[] keys)
    {
        foreach (var key in keys)
        {
            key.OnPressed += _ => OnDegauss?.Invoke();
        }
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        UpdateTubes(args.DeltaSeconds);

        var powered = _entities.System<SharedPowerReceiverSystem>().IsPowered(Console);
        if (powered == _powered)
            return;

        _powered = powered;
        _blocker.Visible = !powered;
        SetPowered(this, powered);
    }

    private void UpdateTubes(float frameTime)
    {
        if (!_entities.TryGetComponent<ScreenMagnetismComponent>(Console, out var magnetism))
            return;

        if (_screens.Count == 0)
            FindScreens(this);

        var fade = WarpFade * frameTime;
        _warp = _warp is { } shown
            ? shown + Math.Clamp(magnetism.Warp - shown, -fade, fade)
            : magnetism.Warp;

        var wobble = 0f;
        if (magnetism.DegaussedAt is { } degaussedAt)
        {
            var since = (float) (_timing.CurTime - degaussedAt).TotalSeconds;
            if (since is >= 0f and < WobbleSeconds)
            {
                wobble = magnetism.DegaussStrength
                    * MathF.Exp(-since * WobbleSettle)
                    * Math.Min(1f, (WobbleSeconds - since) / WobbleTail);
            }
        }

        for (var i = 0; i < _screens.Count; i++)
        {
            var screen = _screens[i];
            screen.Warp = _warp.Value;
            screen.Wobble = wobble;
            screen.Seed = (magnetism.Seed + i * ScreenSeedStep) % 1f;
        }
    }

    private void FindScreens(Control control)
    {
        foreach (var child in control.Children)
        {
            if (child is CrtScreen screen)
                _screens.Add(screen);

            FindScreens(child);
        }
    }

    private static void SetPowered(Control control, bool powered)
    {
        switch (control)
        {
            case SegmentDisplay display:
                display.Powered = powered;
                return;
            case DotStrip strip:
                strip.Powered = powered;
                return;
            case ConsoleLamp lamp:
                lamp.Powered = powered;
                return;
            case TextEdit edit:
                edit.Editable = powered;
                return;
            case LineEdit edit:
                edit.Editable = powered;
                return;
            case ConsolePortrait portrait:
                portrait.Powered = powered;
                return;
            case PanelContainer panel when IsScreen(panel):
                foreach (var child in panel.Children)
                {
                    if (child is CrtScreen crt)
                        crt.Powered = powered;
                    else
                        child.Modulate = powered ? Color.White : Color.Transparent;
                }

                break;
        }

        foreach (var child in control.Children)
        {
            SetPowered(child, powered);
        }
    }

    private static bool IsScreen(Control panel)
    {
        return panel.HasStyleClass(CommandConsoleSheetlet.StyleClassScreen)
            || panel.HasStyleClass(CommandConsoleSheetlet.StyleClassScreenError);
    }

    protected override DragMode GetDragModeFor(Vector2 relativeMousePos)
    {
        return relativeMousePos.Y < HeaderHeight ? DragMode.Move : DragMode.None;
    }
}
