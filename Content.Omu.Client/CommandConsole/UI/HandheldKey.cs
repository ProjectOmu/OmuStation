// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class HandheldKey : ContainerButton
{
    private const float Chamfer = 6f;
    private const float Lip = 3f;
    private const float PressedLip = 1f;
    private const float PressDepth = 2f;

    private readonly Label _label = new()
    {
        StyleClasses = { CommandConsoleSheetlet.StyleClassKeyLabel },
        HorizontalAlignment = HAlignment.Center,
    };

    private readonly TextureRect _icon = new()
    {
        Stretch = TextureRect.StretchMode.KeepAspectCentered,
        SetSize = new Vector2(14, 14),
        HorizontalAlignment = HAlignment.Center,
        VerticalAlignment = VAlignment.Center,
        Visible = false,
    };


    public HandheldKey()
    {
        SetOnlyStyleClass(CommandConsoleSheetlet.StyleClassKey);
        ModulateSelfOverride = Color.White;
        MuteSounds = true;
        VerticalAlignment = VAlignment.Center;
        AddChild(_label);
        AddChild(_icon);
        OnButtonDown += _ => CommandConsoleSounds.Play(CommandConsoleSounds.KeyPress.Down);
        OnButtonUp += _ => CommandConsoleSounds.Play(CommandConsoleSounds.KeyPress.Up);
    }

    public string? Text
    {
        get => _label.Text;
        set => _label.Text = value?.ToUpperInvariant();
    }

    public string Icon
    {
        set
        {
            _icon.TexturePath = value;
            _icon.Visible = true;
        }
    }

    public bool Small
    {
        set
        {
            _label.SetOnlyStyleClass(value
                ? CommandConsoleSheetlet.StyleClassKeyLabelSmall
                : CommandConsoleSheetlet.StyleClassKeyLabel);
            SetOnlyStyleClass(value ? CommandConsoleSheetlet.StyleClassKeySmall : CommandConsoleSheetlet.StyleClassKey);
        }
    }

    public HandheldKeyHalf Half { get; set; }

    public Color Tint { get; set; } = Color.FromHex("#464966");

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var pressed = DrawMode == DrawModeEnum.Pressed;
        var unit = UIScale;
        var width = PixelSize.X;
        var top = pressed && Half != HandheldKeyHalf.Bottom ? PressDepth * unit : 0;
        var lip = Half == HandheldKeyHalf.Top ? 0 : pressed ? PressedLip : Lip;
        var bottom = PixelSize.Y - lip * unit;
        var cut = Half == HandheldKeyHalf.Bottom ? 0 : Chamfer * unit;
        var lowCut = Half == HandheldKeyHalf.Top ? 0 : Chamfer * unit;

        Shape(handle, top, PixelSize.Y, width, cut, lowCut, CommandConsoleColors.Scaled(Tint, 0.55f));
        var face = DrawMode == DrawModeEnum.Hover ? CommandConsoleColors.Scaled(Tint, 1.13f) : Tint;
        Shape(handle, top, bottom, width, cut, lowCut, face);
    }

    private void Shape(DrawingHandleScreen handle,
        float top,
        float bottom,
        float width,
        float cut,
        float lowCut,
        Color color)
    {
        var corners = new[]
        {
            new Vector2(0, top),
            new Vector2(width - cut, top),
            new Vector2(width, top + cut),
            new Vector2(width, bottom),
            new Vector2(lowCut, bottom),
            new Vector2(0, bottom - lowCut),
        };

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, corners, Color.ToSrgb(color));
    }
}

public enum HandheldKeyHalf : byte
{
    Whole,
    Top,
    Bottom,
}
