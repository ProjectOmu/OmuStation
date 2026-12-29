// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Robust.Client.Utility;
using Robust.Shared.ContentPack;
using Robust.Shared.Utility;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Omu.Client.CommandConsole.UI;

public enum LcdIcon
{
    Message,
    Alert,
    Requests,
    Log,
}

internal static class LcdFont
{
    public const int GlyphWidth = 5;
    public const int GlyphHeight = 7;
    public const int Advance = 6;
    public const int IconSize = 16;

    private const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789:;.,-=></!?'\"()[]*+#%$@_&";
    private static readonly ResPath GlyphSheet = new("/Textures/_Omu/Interface/CommandConsole/lcd_glyphs.png");
    private static readonly ResPath IconSheet = new("/Textures/_Omu/Interface/CommandConsole/lcd_icons.png");

    private static readonly bool[,] Glyphs = Load(GlyphSheet);
    private static readonly bool[,] Icons = Load(IconSheet);

    public static int Glyph(char character)
    {
        return Characters.IndexOf(char.ToUpperInvariant(character));
    }

    public static bool GlyphDot(int glyph, int column, int row)
    {
        return Glyphs[glyph * Advance + column, row];
    }

    public static bool IconDot(LcdIcon icon, int column, int row)
    {
        return Icons[(int) icon * (IconSize + 1) + column, row];
    }

    private static bool[,] Load(ResPath path)
    {
        using var stream = IoCManager.Resolve<IResourceManager>().ContentFileRead(path);
        using var image = Image.Load<Rgba32>(stream);
        var pixels = image.GetPixelSpan();
        var dots = new bool[image.Width, image.Height];
        for (var row = 0; row < image.Height; row++)
        {
            for (var column = 0; column < image.Width; column++)
            {
                dots[column, row] = pixels[row * image.Width + column].A > 127;
            }
        }

        return dots;
    }
}
