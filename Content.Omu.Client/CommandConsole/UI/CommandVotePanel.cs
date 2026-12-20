// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Linq;
using Content.Omu.Shared.CommandConsole;
using Content.Shared.Access;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class CommandVotePanel : BoxContainer
{
    [Dependency] private readonly ILocalizationManager _loc = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private readonly ConsoleLamp[] _stages = [new(), new(), new(), new()];
    private BoxContainer _reviewStage = default!;
    private readonly BoxContainer _slots = new() { Orientation = LayoutOrientation.Vertical, SeparationOverride = 4 };
    private readonly EngravedLabel _timerLabel = new();
    private readonly SegmentDisplay _timer = new() { DigitScale = 1.2f, Text = "--:--" };
    private readonly ConsoleKey _sign = new() { Tone = ConsoleKeyTone.Green, HorizontalExpand = true };
    private readonly ConsoleKey _deny = new() { Tone = ConsoleKeyTone.Red, Lamp = false };
    private TimeSpan? _until;

    public event Action? OnSign;
    public event Action? OnDeny;

    public float StageLampSize
    {
        set
        {
            foreach (var lamp in _stages)
            {
                lamp.Diameter = value;
            }
        }
    }

    public CommandVotePanel()
    {
        IoCManager.InjectDependencies(this);

        Orientation = LayoutOrientation.Vertical;
        SeparationOverride = 9;
        VerticalExpand = true;

        var stages = new BoxContainer { Orientation = LayoutOrientation.Horizontal, SeparationOverride = 4 };
        string[] names = ["requested", "signed", "centcomm", "inbound"];
        for (var index = 0; index < _stages.Length; index++)
        {
            var column = new BoxContainer
            {
                Orientation = LayoutOrientation.Vertical,
                HorizontalExpand = true,
                SeparationOverride = 3,
                Children =
                {
                    _stages[index],
                    new EngravedLabel
                    {
                        Text = Loc.GetString($"command-console-stage-{names[index]}"),
                        FontSize = 7,
                        Tracking = 0.04f,
                        HorizontalAlignment = HAlignment.Center,
                    },
                },
            };
            stages.AddChild(column);
            if (names[index] == "centcomm")
                _reviewStage = column;
        }

        _deny.Text = Loc.GetString("command-console-deny");
        _sign.OnPressed += _ => OnSign?.Invoke();
        _deny.OnPressed += _ => OnDeny?.Invoke();

        AddChild(new EngravedLabel
        {
            Text = Loc.GetString("command-console-cosign"),
            Gold = true,
            HorizontalAlignment = HAlignment.Left,
        });
        AddChild(stages);
        AddChild(_slots);
        AddChild(new Control { VerticalExpand = true });
        AddChild(new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            Children = { _timerLabel, new Control { HorizontalExpand = true }, _timer },
        });
        AddChild(new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            SeparationOverride = 5,
            Children = { _sign, _deny },
        });
    }

    public void Show(CommandRequestPrototype? proto, bool ending, CommandRequestVote? vote, CommandConsoleAccess access)
    {
        var active = proto != null && vote != null && vote.Id == proto.ID ? vote : null;
        var status = active?.Status;

        _stages[0].Set(active != null ? CommandConsoleColors.Green : null);
        _stages[1].Set(status switch
        {
            CommandRequestStatus.Open => CommandConsoleColors.Amber,
            CommandRequestStatus.Review or CommandRequestStatus.Inbound => CommandConsoleColors.Green,
            _ => null,
        }, status == CommandRequestStatus.Open);
        _reviewStage.Visible = proto?.Review != CommandRequestReview.None;
        _stages[2].Set(status switch
        {
            CommandRequestStatus.Review => CommandConsoleColors.Amber,
            CommandRequestStatus.Inbound => CommandConsoleColors.Green,
            _ => active?.Approved == true ? CommandConsoleColors.Green : null,
        }, status == CommandRequestStatus.Review);
        _stages[3].Set(status == CommandRequestStatus.Inbound ? CommandConsoleColors.Green : null, true);

        _slots.RemoveAllChildren();
        if (proto != null)
        {
            var signers = proto.SignersFor(active?.Ending ?? ending);
            for (var index = 0; index < signers.Count; index++)
            {
                var signature = active != null && index < active.Signatures.Count ? active.Signatures[index] : default;
                _slots.AddChild(Slot(signers[index], signature, active != null));
            }
        }

        _until = active?.Until;
        _timerLabel.Text = Loc.GetString(status switch
        {
            CommandRequestStatus.Open => "command-console-timer-expires",
            CommandRequestStatus.Review => "command-console-timer-review",
            CommandRequestStatus.Inbound => "command-console-timer-inbound",
            _ => "command-console-timer",
        });
        UpdateTimer();

        var centComm = access == CommandConsoleAccess.CentComm;
        _sign.Text = Loc.GetString(centComm ? "command-console-approve" : "command-console-authorize");
        _sign.Disabled = centComm
            ? status is not (CommandRequestStatus.Open or CommandRequestStatus.Review) || active!.Approved
            : status != CommandRequestStatus.Open;
        _sign.SetLamp(_sign.Disabled ? null : CommandConsoleColors.Green);
        _deny.Disabled = status is not (CommandRequestStatus.Open or CommandRequestStatus.Review);
    }

    protected override void Resized()
    {
        base.Resized();
        _sign.InvalidateMeasure();
        _deny.InvalidateMeasure();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        UpdateTimer();
    }

    private void UpdateTimer()
    {
        if (_until is not { } until)
        {
            _timer.Text = "--:--";
            return;
        }

        _timer.Text = CommandRequestBoard.Clock(until - _timing.CurTime);
    }

    private string ShortName(ProtoId<AccessLevelPrototype> access)
    {
        if (_loc.TryGetString($"command-console-access-{access.Id}", out var shortName))
            return shortName;

        return _prototype.TryIndex(access, out var level) ? level.GetAccessLevelName() : access.Id;
    }

    private Control Slot(List<ProtoId<AccessLevelPrototype>> accesses, CommandRequestSignature signature, bool active)
    {
        var signed = signature.Name != null;
        var heading = signed
            ? Loc.GetString("command-console-signed-by")
            : string.Join(" / ", accesses.Select(ShortName));

        var label = new RichTextLabel { HorizontalExpand = true };
        label.SetMessage(FormattedMessage.FromUnformatted(heading.ToUpperInvariant()), CommandConsoleColors.Engraved);
        label.SetOnlyStyleClass(CommandConsoleSheetlet.StyleClassEngraved);

        var name = signature.Name ?? Loc.GetString(active ? "command-console-awaiting" : "command-console-no-vote");
        var who = new RichTextLabel { HorizontalExpand = true };
        who.SetMessage(FormattedMessage.FromUnformatted(name), signed ? Color.White : CommandConsoleColors.Engraved);
        who.SetOnlyStyleClass(CommandConsoleSheetlet.StyleClassKeyLabel);

        var lamp = new ConsoleLamp();
        if (active)
            lamp.Set(signed ? CommandConsoleColors.Green : CommandConsoleColors.Red, !signed);

        return new PanelContainer
        {
            StyleClasses = { CommandConsoleSheetlet.StyleClassWell },
            Children =
            {
                new BoxContainer
                {
                    Orientation = LayoutOrientation.Horizontal,
                    SeparationOverride = 7,
                    Children =
                    {
                        lamp,
                        new BoxContainer
                        {
                            Orientation = LayoutOrientation.Vertical,
                            HorizontalExpand = true,
                            Children = { label, who },
                        },
                    },
                },
            },
        };
    }
}
