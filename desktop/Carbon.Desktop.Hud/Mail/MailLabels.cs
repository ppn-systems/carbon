// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>
/// The mail window's strings, built when the pushed contents, the window's own state or the language changes, so that
/// drawing an unchanged window allocates nothing.
/// </summary>
public sealed class MailLabels
{
    private const float DetailWidth = 340f;
    private const int MaxLines = 9;
    private MailContents? _contents;
    private int _revision = -1;
    private int _version;

    /// <summary>Gets the list rows.</summary>
    public MailRow[] Rows { get; private set; } = [];

    /// <summary>Gets the page line.</summary>
    public string Page { get; private set; } = string.Empty;

    /// <summary>Gets the opened letter's sender line.</summary>
    public string From { get; private set; } = string.Empty;

    /// <summary>Gets the opened letter's time line.</summary>
    public string Time { get; private set; } = string.Empty;

    /// <summary>Gets the opened letter's gold line.</summary>
    public string Gold { get; private set; } = string.Empty;

    /// <summary>Gets the opened letter's message, wrapped.</summary>
    public List<string> Body { get; private set; } = [];

    /// <summary>Gets the postage line of the new letter.</summary>
    public string Postage { get; private set; } = string.Empty;

    /// <summary>Gets the line saying what the wallet pays.</summary>
    public string Total { get; private set; } = string.Empty;

    /// <summary>Gets the message being written, wrapped.</summary>
    public List<string> Preview { get; private set; } = [];

    /// <summary>Gets the opened letter, or <see langword="null"/>.</summary>
    public static MailEntry? Opened(MailContents contents, MailViewState view)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(view);
        for (int i = 0; i < contents.Letters.Count; i++)
        {
            if (contents.Letters[i].Id == view.Selected)
            {
                return contents.Letters[i];
            }
        }

        return null;
    }

    /// <summary>Rebuilds the strings when something they show has changed.</summary>
    /// <param name="contents">What the server pushed.</param>
    /// <param name="view">The window's own state.</param>
    /// <param name="inventory">Counts the attached stacks.</param>
    /// <param name="font">Font the text is wrapped with.</param>
    public void Refresh(MailContents contents, MailViewState view, IWorldInventoryView inventory, BitmapFont font)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(font);
        int version = GameText.Current.Version;
        if (ReferenceEquals(_contents, contents) && _revision == view.Revision && _version == version)
        {
            return;
        }

        _contents = contents;
        _revision = view.Revision;
        _version = version;

        MailRow[] rows = new MailRow[contents.Letters.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            MailEntry letter = contents.Letters[i];
            string sender = letter.Returned ? GameText.Format("mail.returned", new TextArg("name", Name(letter))) : Name(letter);
            string info = Left(letter.SecondsLeft);
            if (letter.HasContents)
            {
                info = GameText.Format("mail.has_contents", new TextArg("time", info));
            }

            rows[i] = new MailRow(sender, info);
        }

        this.Rows = rows;
        int pages = Math.Max(1, ((contents.Total - 1) / Carbon.Contracts.Items.MailLimits.PageSize) + 1);
        this.Page = string.Create(CultureInfo.InvariantCulture, $"{contents.Page + 1}/{pages}");

        MailEntry? opened = Opened(contents, view);
        this.From = opened is null ? string.Empty : GameText.Format(opened.Returned ? "mail.returned" : "mail.from", new TextArg("name", Name(opened)));
        this.Time = opened is null ? string.Empty : Left(opened.SecondsLeft);
        this.Gold = opened is { Gold: > 0L } ? GameText.Format("mail.gold", new TextArg("gold", MailText.Gold(opened.Gold))) : string.Empty;
        this.Body = opened is null ? [] : Wrap(opened.Text, font, DetailWidth);
        this.Preview = Wrap(view.Message.Text, font, MailLayout.PanelW - 48f);

        int stacks = 0;
        for (int i = 0; i < view.Attached.Length; i++)
        {
            stacks += view.Attached[i] < 0 ? 0 : 1;
        }

        long gold = long.TryParse(view.Gold.Text, NumberStyles.None, CultureInfo.InvariantCulture, out long typed) ? typed : 0L;

        // The server's arithmetic on the server's terms, so the window shows what will be charged.
        long postage = contents.Postage + (contents.PostagePerItem * stacks) + (gold * contents.GoldPercent / 100L);
        this.Postage = GameText.Format("mail.postage", new TextArg("gold", MailText.Gold(postage)));
        this.Total = GameText.Format("mail.total", new TextArg("gold", MailText.Gold(postage + gold)));
    }

    // A letter from the game carries no name (ADR-120 D3).
    private static string Name(MailEntry letter) => letter.Sender.Length == 0 ? GameText.Get("rift.sender") : letter.Sender;

    private static string Left(int seconds) => seconds >= 86_400
        ? GameText.Format("mail.days_left", new TextArg("count", seconds / 86_400))
        : GameText.Format("mail.hours_left", new TextArg("count", Math.Max(1, seconds / 3_600)));

    private static List<string> Wrap(string text, BitmapFont font, float width)
    {
        List<string> lines = new(MaxLines);
        int start = 0;
        while (start < text.Length && lines.Count < MaxLines)
        {
            int end = start + 1;
            int space = -1;
            while (end < text.Length && font.MeasureString(text.AsSpan(start, end - start + 1), TextLayoutOptions.Default).Width <= width)
            {
                if (text[end] == ' ')
                {
                    space = end;
                }

                end++;
            }

            int cut = end >= text.Length || space <= start ? end : space;
            lines.Add(text[start..cut].Trim());
            start = cut;
        }

        return lines;
    }
}
