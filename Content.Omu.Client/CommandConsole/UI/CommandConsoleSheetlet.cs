// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Content.Client.Resources;
using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Fonts;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Omu.Client.CommandConsole.UI;

[CommonSheetlet]
public sealed class CommandConsoleSheetlet : Sheetlet<PalettedStylesheet>
{
    public const string StyleClassPlate = "CommandConsolePlate";
    public const string StyleClassWell = "CommandConsoleWell";
    public const string StyleClassBezel = "CommandConsoleBezel";
    public const string StyleClassScreen = "CommandConsoleScreen";
    public const string StyleClassScreenError = "CommandConsoleScreenError";
    public const string StyleClassPlacard = "CommandConsolePlacard";
    public const string StyleClassKey = "CommandConsoleKey";
    public const string StyleClassKeySmall = "CommandConsoleKeySmall";
    public const string StyleClassKeyBig = "CommandConsoleKeyBig";
    public const string StyleClassKeyLabelBig = "CommandConsoleKeyLabelBig";
    public const string StyleClassKeyLabelSmall = "CommandConsoleKeyLabelSmall";
    public const string StyleClassKeyLabel = "CommandConsoleKeyLabel";
    public const string StyleClassRow = "CommandConsoleRow";
    public const string StyleClassRowSelected = "CommandConsoleRowSelected";
    public const string StyleClassEngraved = "CommandConsoleEngraved";
    public const string StyleClassScreenText = "CommandConsoleScreenText";
    public const string StyleClassScreenScroll = "CommandConsoleScreenScroll";

    public const string ScreenFont = "/Fonts/_Omu/KodeMono/KodeMono-Regular.ttf";

    public override StyleRule[] GetRules(PalettedStylesheet sheet, object config)
    {
        var screenFont = ResCache.GetFont(ScreenFont, 11);
        var engravedFont = sheet.BaseFont.GetFont(8, FontKind.Bold);
        var keyFont = sheet.BaseFont.GetFont(11, FontKind.Bold);

        var smallKeyFont = sheet.BaseFont.GetFont(10, FontKind.Bold);

        var keyUp = KeySpacing(10, 5, 7);
        var keyDown = KeySpacing(10, 7, 5);
        var smallUp = KeySpacing(7, 3, 5);
        var bigUp = KeySpacing(14, 9, 10);
        var bigDown = KeySpacing(14, 11, 8);
        var smallDown = KeySpacing(7, 5, 3);
        var row = Box("#373744", "#373744", 0, 7, 3);
        var rowSelected = Box("#4B4B56", "#A88B5E", 0, 7, 3);

        var rules = new List<StyleRule>
        {
            E<PanelContainer>().Class(StyleClassPlate).Panel(Screwed("#2C2C33", "#3D4059", 2, 10, 8)),
            E<PanelContainer>().Class(StyleClassWell).Panel(Box("#1B1B20", "#000000", 1, 7, 6)),
            E<PanelContainer>().Class(StyleClassBezel).Panel(Box("#161619", "#36384B", 1, 7, 6)),
            E<PanelContainer>().Class(StyleClassScreen).Panel(Box("#0C0805", "#000000", 2, 0, 0)),
            E<PanelContainer>().Class(StyleClassScreenError).Panel(Box("#2A0606", "#000000", 2, 0, 0)),
            E<PanelContainer>().Class(StyleClassPlacard).Panel(Screwed("#1A1918", "#050506", 1, 14, 10)),

            E<Label>().Class(StyleClassKeyLabel).Font(keyFont).FontColor(Color.White),
            E<Label>().Class(StyleClassKeyLabelSmall).Font(smallKeyFont).FontColor(Color.White),
            E<Label>().Class(StyleClassKeyLabelBig)
                .Font(sheet.BaseFont.GetFont(12, FontKind.Bold))
                .FontColor(Color.White),
            E<Label>().Class(StyleClassEngraved).Font(engravedFont).FontColor(CommandConsoleColors.Engraved),
            E<RichTextLabel>().Class(StyleClassEngraved).Font(engravedFont),
            E<RichTextLabel>().Class(StyleClassKeyLabel).Font(keyFont),
            E<Label>().Class(StyleClassScreenText).Font(screenFont).FontColor(CommandConsoleColors.Phosphor),
            E<RichTextLabel>().Class(StyleClassScreenText).Font(screenFont),
            E<TextEdit>().Class(StyleClassScreenText).Font(screenFont).FontColor(CommandConsoleColors.Phosphor),
            E<LineEdit>().Class(StyleClassScreenText)
                .Font(screenFont)
                .FontColor(CommandConsoleColors.Phosphor)
                .Prop(LineEdit.StylePropertyStyleBox, new StyleBoxEmpty()),
            E<ScrollContainer>().Class(StyleClassScreenScroll).ParentOf(E<VScrollBar>())
                .Prop(ScrollBar.StylePropertyGrabber, ScrollGrabber(CommandConsoleColors.PhosphorDim.WithAlpha(0.5f))),
            E<ScrollContainer>().Class(StyleClassScreenScroll).ParentOf(E<VScrollBar>().PseudoHovered())
                .Prop(ScrollBar.StylePropertyGrabber, ScrollGrabber(CommandConsoleColors.PhosphorDim)),
            E<ScrollContainer>().Class(StyleClassScreenScroll).ParentOf(E<VScrollBar>().PseudoPressed())
                .Prop(ScrollBar.StylePropertyGrabber, ScrollGrabber(CommandConsoleColors.Phosphor)),
        };

        AddButton(rules, StyleClassKey, keyUp, keyUp, keyDown, keyUp);
        AddButton(rules, StyleClassKeySmall, smallUp, smallUp, smallDown, smallUp);
        AddButton(rules, StyleClassKeyBig, bigUp, bigUp, bigDown, bigUp);
        AddButton(rules, StyleClassRow, row, Box("#41414F", "#41414F", 0, 7, 3), rowSelected, row);
        AddButton(rules, StyleClassRowSelected, rowSelected, rowSelected, rowSelected, rowSelected);

        return rules.ToArray();
    }

    private static void AddButton(List<StyleRule> rules,
        string styleClass,
        StyleBox normal,
        StyleBox hovered,
        StyleBox pressed,
        StyleBox disabled)
    {
        rules.Add(E<ContainerButton>().Class(styleClass).PseudoNormal().Box(normal));
        rules.Add(E<ContainerButton>().Class(styleClass).PseudoHovered().Box(hovered));
        rules.Add(E<ContainerButton>().Class(styleClass).PseudoPressed().Box(pressed));
        rules.Add(E<ContainerButton>().Class(styleClass).PseudoDisabled().Box(disabled));
    }

    private static StyleBoxFlat ScrollGrabber(Color color)
    {
        return new StyleBoxFlat
        {
            BackgroundColor = color,
            ContentMarginLeftOverride = 4,
            ContentMarginTopOverride = 10,
        };
    }

    private static StyleBoxEmpty KeySpacing(float horizontal, float top, float bottom)
    {
        var box = new StyleBoxEmpty();
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, horizontal);
        box.SetContentMarginOverride(StyleBox.Margin.Top, top);
        box.SetContentMarginOverride(StyleBox.Margin.Bottom, bottom);
        return box;
    }

    private static StyleBoxFlat Box(string fill, string border, float thickness, float horizontal, float vertical)
    {
        var box = new StyleBoxFlat
        {
            BackgroundColor = Color.FromHex(fill),
            BorderColor = Color.FromHex(border),
            BorderThickness = new Thickness(thickness),
        };
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, horizontal);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, vertical);
        return box;
    }

    private static ScrewPlateStyleBox Screwed(string fill,
        string edge,
        float thickness,
        float horizontal,
        float vertical)
    {
        var box = new ScrewPlateStyleBox
        {
            Fill = Color.FromHex(fill),
            Edge = Color.FromHex(edge),
            EdgeThickness = thickness,
        };
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, horizontal);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, vertical);
        return box;
    }
}
