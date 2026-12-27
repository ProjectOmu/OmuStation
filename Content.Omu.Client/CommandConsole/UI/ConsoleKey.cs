// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Audio;
using Robust.Shared.Input;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class ConsoleKey : ContainerButton
{
    private const float Chamfer = 6f;
    internal const float Lip = 3f;
    internal const float PressedLip = 1f;
    internal const float PressDepth = 2f;
    internal const float ShadeHeight = 0.45f;
    private const float LatchedShade = 0.8f;

    private static readonly (Color Fill, Color Edge) Off = (Color.FromHex("#30313C"), Color.FromHex("#1E1E25"));
    internal static readonly Color Highlight = Color.White.WithAlpha(0.07f);
    internal static readonly Color TopEdge = Color.White.WithAlpha(0.16f);
    private static readonly (Color Fill, Color Hover, Color Edge) Navy =
        (Color.FromHex("#464966"), Color.FromHex("#575B7F"), Color.FromHex("#26283A"));
    private static readonly (Color Fill, Color Hover, Color Edge) Green =
        (Color.FromHex("#3E6C45"), Color.FromHex("#4A7D52"), Color.FromHex("#213B26"));
    private static readonly (Color Fill, Color Hover, Color Edge) Red =
        (Color.FromHex("#AB3232"), Color.FromHex("#BD3C3C"), Color.FromHex("#5C1717"));

    private readonly ConsoleLamp _lamp = new();
    private readonly Label _label = new() { StyleClasses = { CommandConsoleSheetlet.StyleClassKeyLabel } };
    private bool _down;
    private bool _small;
    private bool _big;

    public ConsoleKey()
    {
        SetOnlyStyleClass(CommandConsoleSheetlet.StyleClassKey);
        ModulateSelfOverride = Color.White;
        MuteSounds = true;
        VerticalAlignment = VAlignment.Center;
        AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 6,
            HorizontalAlignment = HAlignment.Left,
            Children = { _lamp, _label },
        });
        OnButtonDown += _ => CommandConsoleSounds.Play(Click.Down);
        OnButtonUp += _ => CommandConsoleSounds.Play(Click.Up);
    }

    public (SoundSpecifier Down, SoundSpecifier Up) Click { get; set; } = CommandConsoleSounds.KeyPress;

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (Disabled && args.Function == EngineKeyFunctions.UIClick)
            CommandConsoleSounds.PlayRefusal(DeniedSound);
    }

    public string? Text
    {
        get => _label.Text;
        set => _label.Text = value?.ToUpperInvariant();
    }

    public bool Lamp
    {
        set => _lamp.Visible = value;
    }

    public ConsoleKeyTone Tone { get; set; }

    public bool Down
    {
        set => _down = value;
    }

    public SoundSpecifier DeniedSound { get; set; } = CommandConsoleSounds.Deny;

    public bool Big
    {
        set
        {
            _big = value;
            _label.SetOnlyStyleClass(value
                ? CommandConsoleSheetlet.StyleClassKeyLabelBig
                : CommandConsoleSheetlet.StyleClassKeyLabel);
            UpdateStyle();
        }
    }

    public bool Small
    {
        set
        {
            _small = value;
            _label.SetOnlyStyleClass(value
                ? CommandConsoleSheetlet.StyleClassKeyLabelSmall
                : CommandConsoleSheetlet.StyleClassKeyLabel);
            UpdateStyle();
        }
    }

    public void SetLamp(Color? color, bool blink = false)
    {
        _lamp.Set(color, blink);
    }

    private void UpdateStyle()
    {
        SetOnlyStyleClass(_big
            ? CommandConsoleSheetlet.StyleClassKeyBig
            : _small ? CommandConsoleSheetlet.StyleClassKeySmall : CommandConsoleSheetlet.StyleClassKey);
    }

    protected override void DrawModeChanged()
    {
        base.DrawModeChanged();
        _label.FontColorOverride = Disabled ? CommandConsoleColors.Engraved.WithAlpha(0.6f) : null;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var palette = Tone switch
        {
            ConsoleKeyTone.Green => Green,
            ConsoleKeyTone.Red => Red,
            _ => Navy,
        };

        var mode = DrawMode;
        var fill = mode == DrawModeEnum.Disabled ? Off.Fill
            : _down ? CommandConsoleColors.Scaled(palette.Fill, LatchedShade)
            : mode == DrawModeEnum.Hover ? palette.Hover
            : palette.Fill;
        var edge = mode == DrawModeEnum.Disabled ? Off.Edge : palette.Edge;
        var pressed = mode == DrawModeEnum.Pressed;

        var unit = UIScale;
        var width = PixelSize.X;
        var top = pressed ? PressDepth * unit : 0;
        var bottom = PixelSize.Y - (pressed ? PressedLip : Lip) * unit;
        var cut = Chamfer * unit;

        Shape(handle, top, PixelSize.Y, width, cut, edge);
        Shape(handle, top, bottom, width, cut, fill);

        var shade = top + (bottom - top) * ShadeHeight;
        Polygon(handle, Highlight,
            new Vector2(0, top),
            new Vector2(width - cut, top),
            new Vector2(width, top + cut),
            new Vector2(width, shade),
            new Vector2(0, shade));
        handle.DrawLine(new Vector2(0, top), new Vector2(width - cut, top), TopEdge);
    }

    private void Shape(DrawingHandleScreen handle, float top, float bottom, float width, float cut, Color color)
    {
        Polygon(handle, color,
            new Vector2(0, top),
            new Vector2(width - cut, top),
            new Vector2(width, top + cut),
            new Vector2(width, bottom),
            new Vector2(cut, bottom),
            new Vector2(0, bottom - cut));
    }

    private void Polygon(DrawingHandleScreen handle, Color color, params Vector2[] corners)
    {
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, corners, Color.ToSrgb(color));
    }
}

public enum ConsoleKeyTone : byte
{
    Navy,
    Green,
    Red,
}
