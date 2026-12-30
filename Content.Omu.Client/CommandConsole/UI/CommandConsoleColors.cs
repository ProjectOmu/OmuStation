// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

namespace Content.Omu.Client.CommandConsole.UI;

internal static class CommandConsoleColors
{
    public static readonly Color Phosphor = Color.FromHex("#FFB341");
    public static readonly Color PhosphorFaint = Color.FromHex("#21170A");
    public static readonly Color PhosphorDim = Color.FromHex("#B47C2B");
    public static readonly Color Inverse = Color.FromHex("#0C0806");
    public static readonly Color Gold = Color.FromHex("#A88B5E");
    public static readonly Color Engraved = Color.FromHex("#8E8E99");
    public static readonly Color Amber = Color.FromHex("#FFB341");
    public static readonly Color Green = Color.FromHex("#5EE07A");
    public static readonly Color Red = Color.FromHex("#FF4646");
    public static readonly Color ErrorText = Color.FromHex("#FF6A5A");
    public static readonly Color ErrorDim = Color.FromHex("#A8403A");
    public static readonly Color Bezel = Color.FromHex("#3A3A42");
    public static readonly Color ScreenBack = Color.FromHex("#070504");

    public static Color Scaled(Color color, float amount)
    {
        return new Color(MathF.Min(1f, color.R * amount),
            MathF.Min(1f, color.G * amount),
            MathF.Min(1f, color.B * amount),
            color.A);
    }
}
