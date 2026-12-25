// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>
/// The chat panel's state (ADR-058), put together from its parts; only what concerns several of them is decided here. The
/// scene drives it; the widget draws it. Needs no GL context.
/// </summary>
public sealed class ChatPanelState
{
    /// <summary>Initializes a new instance of the <see cref="ChatPanelState"/> class.</summary>
    /// <param name="time">The clock offers expire by.</param>
    public ChatPanelState(TimeProvider? time = null)
    {
        this.Offers = new ChatOffers(this.Log, time ?? TimeProvider.System);
        this.Menu = new ChatNameMenu(() => this.CanInviteToGuild);
    }

    /// <summary>Gets the scrollback.</summary>
    public ChatLog Log { get; } = new();

    /// <summary>Gets the submitted chat and slash command history (50 entries, Up/Down draft preservation).</summary>
    public ChatHistoryBuffer History { get; } = new();

    internal ChatDraft Draft { get; } = new();

    internal ChatAddress Address { get; } = new();

    internal ChatTabView View { get; } = new();

    internal ChatOffers Offers { get; }

    internal ChatBox Box { get; } = new();

    internal ChatNameMenu Menu { get; }

    internal ChatWorldFee Fee { get; } = new();

    internal ChatAnswers Answers { get; } = new();

    /// <summary>Gets whether the player is typing (the panel captures the keyboard).</summary>
    public bool IsTyping { get; private set; }

    /// <summary>Gets how often a message was too long to send; the HUD says why each time it grows.</summary>
    public int TooLongRefusals { get; private set; }

    /// <summary>Gets or sets whether the player is in a guild (the Guild tab is dimmed otherwise; ADR-060).</summary>
    internal bool InGuild { get; set; }

    /// <summary>Gets or sets whether the player's rank may invite to the guild (ADR-060).</summary>
    internal bool CanInviteToGuild { get; set; }

    /// <summary>
    /// Gets whether the box is wanted: the player types, hovers the chat or uses its menu. Otherwise only the newest lines
    /// stand over the world and clicks pass through.
    /// </summary>
    public bool HasBox => this.IsTyping || this.Menu.IsOpen || this.Box.IsHovered;

    /// <summary>Gets whether the box is drawn: wanted, or still leaving.</summary>
    public bool ShowsBox => this.HasBox || this.Box.Open > 0f;

    /// <summary>Gets whether the fee badge shows: the World fee is not zero and the World channel is in use.</summary>
    public bool ShowsWorldFee => this.Fee.Diamonds > 0 && (this.IsTyping ? this.Address.Channel == ChatChannel.World : this.View.Tab == ChatTab.World);

    private bool HoldsPrivateDraft => this.IsTyping && this.Address.Channel == ChatChannel.Whisper && this.Draft.Text.Length > 0;

    /// <summary>Advances the line ages, the offers, the fee's flash and the box.</summary>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="hovered">Whether the mouse is over the panel.</param>
    public void Step(float dt, bool hovered)
    {
        float elapsed = Math.Max(0f, dt);
        this.Box.Age(elapsed);
        this.Offers.CloseExpired();
        this.Fee.Step(elapsed);
        this.Box.Hover(hovered);
        if (!this.HasBox)
        {
            this.View.ToNewest(); // the closed chat shows the newest rows, where the box will show them again
        }
        else if (this.View.Tab == ChatTab.All)
        {
            for (int t = 0; t < ChatTabs.Count; t++)
            {
                this.Log.MarkRead((ChatTab)t); // the All tab shows every line
            }
        }

        this.Box.Move(elapsed, this.HasBox);
    }

    /// <summary>Adds a received line to the scrollback.</summary>
    /// <param name="line">The line.</param>
    public void Add(ChatLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        // ADR-058 D11: an unpaid World line is a visual cue on the fee badge, not a sentence in the log.
        if (line.NoticeKind == SystemNoticeKind.InsufficientDiamonds)
        {
            this.Fee.Flash();
            return;
        }

        if (line.Channel == ChatChannel.Whisper)
        {
            this.Address.NoteWhisper(line.SenderName);
        }

        this.Offers.Arrive(line);
        this.Answers.Arrive(line);
        this.Log.Add(line, this.View.Tab);
        this.Box.Arrive(line);
    }

    /// <summary>Shows a tab, clears its unread count and scrolls to the newest line.</summary>
    /// <param name="tab">The tab.</param>
    public void SelectTab(ChatTab tab)
    {
        this.View.Show(tab);
        this.Log.MarkRead(tab);

        this.Address.Follow(tab, this.IsTyping, this.HoldsPrivateDraft);
    }

    /// <summary>
    /// Moves off the Whisper tab when the input line stays open on another channel, so a line typed on that tab is always
    /// private.
    /// </summary>
    public void LeaveWhisperTabFor(ChatChannel channel)
    {
        if (this.View.Tab == ChatTab.Whisper && channel != ChatChannel.Whisper)
        {
            // The party channel has no tab of its own.
            this.SelectTab(channel is ChatChannel.World or ChatChannel.Nearby or ChatChannel.Guild ? (ChatTab)(byte)channel : ChatTab.All);
            this.Address.Use(channel);
        }
    }

    /// <summary>Starts typing.</summary>
    public void BeginTyping()
    {
        this.Address.HoldReplyTarget();
        this.IsTyping = true;
        this.Menu.Close();
    }

    /// <summary>
    /// Opens the input line from the keyboard. On the Whisper tab it answers the reply target, and with nobody to answer
    /// it stays a whisper that cannot be sent: it never falls back to a public channel.
    /// </summary>
    public void BeginTypingOnTab()
    {
        if (this.View.Tab == ChatTab.Whisper)
        {
            this.Address.AimAtWhisper(this.IsTyping);
        }

        this.BeginTyping();
    }

    /// <summary>Opens the chat input pre-filled with a leading slash <c>'/'</c> (ADR-065).</summary>
    public void BeginCommandTyping()
    {
        this.BeginTypingOnTab();
        this.Draft.Restore("/");
        this.History.ResetNavigation();
    }

    /// <summary>Opens the input line with <c>/report name </c>, leaving the reason to type.</summary>
    public void BeginReport(string name)
    {
        this.BeginCommandTyping();
        this.SetInput($"/report {name} ");
    }

    /// <summary>Starts typing a whisper to <paramref name="name"/>.</summary>
    /// <param name="name">The target.</param>
    public void BeginWhisper(string name)
    {
        // Words typed for one player are not carried to another.
        string target = this.Address.WhisperTarget;
        if (this.HoldsPrivateDraft && target.Length > 0 && !string.Equals(target, name, StringComparison.OrdinalIgnoreCase))
        {
            this.CancelTyping();
        }

        this.Address.WhisperTo(name);
        this.BeginTyping();
    }

    /// <summary>Opens the chat input on the guild channel (ADR-066).</summary>
    public void BeginGuildTyping()
    {
        // Asking for guild chat is explicit, so a typed whisper is dropped rather than carried there.
        if (this.HoldsPrivateDraft)
        {
            this.CancelTyping();
        }

        this.SelectTab(ChatTab.Guild);
        this.Address.Use(ChatChannel.Guild);
        this.BeginTyping();
    }

    /// <summary>Appends a typed character to the open line.</summary>
    /// <returns><see langword="true"/> when the input changed.</returns>
    public bool AppendChar(char ch) => this.IsTyping && this.Edited(this.Draft.Append(ch));

    /// <summary>Deletes the last typed letter of the open line.</summary>
    /// <returns><see langword="true"/> when the input changed.</returns>
    public bool Backspace() => this.IsTyping && this.Edited(this.Draft.RemoveLast());

    /// <summary>Replaces the text of the open line without discarding active history navigation.</summary>
    public void SetInput(string text)
    {
        if (this.IsTyping)
        {
            this.Draft.Replace(text);
        }
    }

    /// <summary>Reopens the input line with <paramref name="text"/> (a line that was not sent).</summary>
    /// <param name="text">The text to put back.</param>
    public void RestoreInput(string text)
    {
        this.BeginTyping();
        this.Draft.Restore(text);
    }

    /// <summary>Puts a message that is too long to send back into the input.</summary>
    public void RefuseTooLong(string typed)
    {
        this.RestoreInput(typed);
        this.TooLongRefusals++;
    }

    /// <summary>Stops typing and drops the typed text.</summary>
    public void CancelTyping()
    {
        this.IsTyping = false;
        this.Draft.Clear();
        this.History.ResetNavigation();
    }

    /// <summary>Takes the typed text and stops typing.</summary>
    /// <returns>The text.</returns>
    public string TakeInput()
    {
        string text = this.Draft.Text;
        this.CancelTyping();
        return text;
    }

    // An edit by hand ends the browsing of the history.
    private bool Edited(bool changed)
    {
        if (changed)
        {
            this.History.ResetNavigation();
        }

        return changed;
    }
}
