// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using System.Text;
using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class DotStrip : Control
{
    private const int Rows = 2;
    private const int Columns = 5;
    private const float CellWidth = 14f;
    private const float CellHeight = 18f;
    private const float CellGap = 2f;
    private const float Padding = 4f;

    private static readonly ProtoId<ShaderPrototype> LetterShader = "SegmentLetters";

    [Dependency] private readonly IPrototypeManager _prototype = default!;

    private readonly Font _font;
    private readonly ShaderInstance _shader;
    private readonly string[] _rows = new string[Rows];

    public DotStrip()
    {
        IoCManager.InjectDependencies(this);

        _shader = _prototype.Index(LetterShader).Instance();
        _font = IoCManager.Resolve<IResourceCache>()
            .GetFont(SegmentDisplay.FontPath, SegmentDisplay.FontSize);
        MouseFilter = MouseFilterMode.Ignore;
        VerticalAlignment = VAlignment.Center;
        HorizontalAlignment = HAlignment.Left;
        Array.Fill(_rows, string.Empty);
    }

    public bool Powered { get; set; } = true;

    public string Text
    {
        set
        {
            var text = value.ToUpperInvariant();
            for (var row = 0; row < Rows; row++)
            {
                var start = row * Columns;
                _rows[row] = start < text.Length
                    ? text.Substring(start, Math.Min(Columns, text.Length - start)).Trim()
                    : string.Empty;
            }
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        return new Vector2(Columns * CellWidth + (Columns - 1) * CellGap + Padding * 2,
            Rows * CellHeight + (Rows - 1) * CellGap + Padding * 2);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        handle.DrawRect(PixelSizeBox, CommandConsoleColors.ScreenBack);
        handle.DrawRect(PixelSizeBox, CommandConsoleColors.Bezel, false);

        var scale = SegmentDisplay.FontScale(MathF.Round(CellHeight * UIScale));
        for (var row = 0; row < Rows; row++)
        {
            var text = _rows[row];
            var first = (Columns - text.Length) / 2;
            for (var column = 0; column < Columns; column++)
            {
                var left = (Padding + column * (CellWidth + CellGap)) * UIScale;
                var top = (Padding + row * (CellHeight + CellGap)) * UIScale;
                var cell = UIBox2.FromDimensions(left, top, CellWidth * UIScale, CellHeight * UIScale);
                handle.DrawRect(cell, CommandConsoleColors.PhosphorFaint);

                var index = column - first;
                if (!Powered || index < 0 || index >= text.Length || char.IsWhiteSpace(text[index]))
                    continue;

                if (!_font.TryGetCharMetrics(new Rune('8'), scale, out var ink))
                    continue;

                var inset = ((cell.Size - new Vector2(ink.Width, ink.Height)) / 2f).Floored();
                var at = cell.TopLeft + inset + new Vector2(-ink.BearingX, ink.BearingY - _font.GetAscent(scale));
                handle.UseShader(_shader);
                handle.DrawString(_font, at, text[index].ToString(), scale, CommandConsoleColors.Phosphor);
                handle.UseShader(null);
            }
        }
    }
}
