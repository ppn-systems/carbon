// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>
/// The mail window's strings, built when the pushed contents, the window's own state or the language changes, so that
/// drawing an unchanged window allocates nothing.
/// </summary>
internal sealed class MailLabels
{
    private const int MaxLines = 8;
    private MailContents? _contents;
    private int _revision = -1;
    private int _version;

    /// <summary>Gets the list rows.</summary>
    public MailRow[] Rows { get; private set; } = [];

    /// <summary>Gets the opened letter's sender line.</summary>
    public string From { get; private set; } = string.Empty;

    /// <summary>Gets the opened letter's time line.</summary>
    public string Time { get; private set; } = string.Empty;

    /// <summary>Gets the opened letter's message, wrapped.</summary>
    public List<string> Body { get; private set; } = [];

    /// <summary>Gets the postage of the new letter.</summary>
    public long Postage { get; private set; }

    /// <summary>Gets what the wallet pays for it: postage and the gold sent.</summary>
    public long Total { get; private set; }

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
    /// <param name="font">Font the text is wrapped and cut with.</param>
    /// <param name="layout">The widths of the window.</param>
    public void Refresh(MailContents contents, MailViewState view, IWorldInventoryView inventory, BitmapFont font, in MailLayout layout)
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

            float width = layout.Letter(i).Width - (2f * UiMetrics.Space2);
            rows[i] = new MailRow(
                NineSliceUiSkin.TruncateToWidth(font, sender, width, UiMetrics.BodyScale),
                NineSliceUiSkin.TruncateToWidth(font, info, width, UiMetrics.CaptionScale));
        }

        this.Rows = rows;
        MailEntry? opened = Opened(contents, view);
        this.From = opened is null ? string.Empty : GameText.Format(opened.Returned ? "mail.returned" : "mail.from", new TextArg("name", Name(opened)));
        this.Time = opened is null ? string.Empty : Left(opened.SecondsLeft);
        this.Body = opened is null ? [] : Wrap(opened.Text, font, layout.Detail.Width - (2f * UiMetrics.CardInset));
        this.Preview = Wrap(view.Message.Text, font, layout.Message.Width - (2f * UiMetrics.Space2));

        int stacks = 0;
        for (int i = 0; i < view.Attached.Length; i++)
        {
            stacks += view.Attached[i] < 0 ? 0 : 1;
        }

        long gold = long.TryParse(view.Gold.Text, NumberStyles.None, CultureInfo.InvariantCulture, out long typed) ? typed : 0L;

        // The server's arithmetic on the server's terms, so the window shows what will be charged.
        long postage = contents.Postage + (contents.PostagePerItem * stacks) + (gold * contents.GoldPercent / 100L);
        this.Postage = postage;
        this.Total = postage + gold;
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
            while (end < text.Length && font.MeasureString(text.AsSpan(start, end - start + 1), TextLayoutOptions.Default, UiMetrics.BodyScale).Width <= width)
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
