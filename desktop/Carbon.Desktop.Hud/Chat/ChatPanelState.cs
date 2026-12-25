// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>
/// The chat panel's state (ADR-058): scrollback, the tab on screen, the input line and its channel, the scroll
/// position, the age of each line, when the box shows and the name context menu. The scene drives it; the widget draws it. Needs no GL context.
/// </summary>
public sealed class ChatPanelState
{
    /// <summary>Longest input line matching the server's slash-command budget.</summary>
    public const int MaxInputLength = ChatLimits.MaxCommandLength;

    /// <summary>Seconds after its arrival that a line stands over the world before it fades.</summary>
    public const float IdleFadeSeconds = 8f;

    /// <summary>Seconds the fade takes.</summary>
    public const float FadeSeconds = 1.2f;

    /// <summary>Seconds the box takes to come in.</summary>
    public const float BoxEnterSeconds = 0.18f;

    /// <summary>Seconds the box takes to leave.</summary>
    public const float BoxLeaveSeconds = 0.13f;

    private readonly TimeProvider _time;
    private readonly StringBuilder _input = new(MaxInputLength);
    private string _inputText = string.Empty;
    // When each kind of offer was last settled: every sender's (null), or one sender's.
    private readonly Dictionary<(SystemNoticeKind Kind, string? Sender), DateTimeOffset> _settledAt = [];
    private readonly ConditionalWeakTable<ChatLine, StrongBox<float>> _arrivals = [];
    private float _clock;

    /// <summary>Initializes a new instance of the <see cref="ChatPanelState"/> class.</summary>
    /// <param name="time">The clock offers expire by.</param>
    public ChatPanelState(TimeProvider? time = null) => _time = time ?? TimeProvider.System;

    /// <summary>Gets the scrollback.</summary>
    public ChatLog Log { get; } = new();

    /// <summary>Gets the submitted chat and slash command history buffer (50 entries, Up/Down draft preservation).</summary>
    public ChatHistoryBuffer History { get; } = new();

    /// <summary>Gets the tab on screen.</summary>
    public ChatTab ActiveTab { get; private set; }

    /// <summary>Gets or sets the channel the input line sends on.</summary>
    public ChatChannel InputChannel { get; set; } = ChatChannel.Nearby;

    /// <summary>Gets or sets the whisper target of the input line.</summary>
    public string WhisperTarget { get; set; } = string.Empty;

    /// <summary>Gets who a reply goes to: the other side of the newest whisper, received or sent. Empty before the first.</summary>
    public string ReplyTarget { get; private set; } = string.Empty;

    /// <summary>
    /// Gets <see cref="ReplyTarget"/> as it was when the input line opened: <c>/r</c> answers it, so a whisper arriving
    /// while the player types does not move the line to somebody else.
    /// </summary>
    public string TypingReplyTarget { get; private set; } = string.Empty;

    /// <summary>Gets whether the player is typing (the panel captures the keyboard).</summary>
    public bool IsTyping { get; private set; }

    /// <summary>Gets the typed text.</summary>
    public string Input => _inputText;

    /// <summary>
    /// Gets how many letters are left, from <see cref="ChatInputLimit.WarnWithin"/> before the limit; <see langword="null"/>
    /// while there is room to spare or nothing is typed. Below zero for a line put back that is too long to send.
    /// </summary>
    public int? LettersLeft
    {
        get
        {
            int left = ChatInputLimit.MaxLength(_inputText) - _inputText.Length;
            return this.IsTyping && left <= ChatInputLimit.WarnWithin ? left : null;
        }
    }

    /// <summary>Gets how often a message was too long to send; the HUD says why each time it grows.</summary>
    public int TooLongRefusals { get; private set; }

    /// <summary>Puts a message that is too long to send back into the input.</summary>
    public void RefuseTooLong(string typed)
    {
        this.RestoreInput(typed);
        this.TooLongRefusals++;
    }

    /// <summary>Gets the newest answer to something the player did (<see cref="ChatTabs.IsAnswer"/>), if any.</summary>
    public ChatLine? LatestAnswer { get; private set; }

    /// <summary>Gets how many answers have arrived.</summary>
    public int AnswerCount { get; private set; }

    /// <summary>Gets or sets how many rows the log is scrolled up from the newest.</summary>
    public int ScrollRows { get; set; }

    /// <summary>
    /// Gets whether the box is wanted: the player types, hovers the chat or uses its menu. Otherwise only the newest lines
    /// stand over the world and clicks pass through.
    /// </summary>
    public bool HasBox => this.IsTyping || this.IsMenuOpen || this.IsHovered;

    /// <summary>Gets how far the box has come in, 0 (gone) to 1 (in place).</summary>
    public float BoxOpen { get; private set; }

    /// <summary>Gets whether the box is drawn: wanted, or still leaving.</summary>
    public bool ShowsBox => this.HasBox || this.BoxOpen > 0f;

    /// <summary>Gets whether the mouse was over the panel on the last <see cref="Step"/>.</summary>
    public bool IsHovered { get; private set; }

    /// <summary>Gets a counter that changes whenever the drawn rows must be rebuilt for a reason other than a new line.</summary>
    public int LayoutRevision { get; private set; }

    /// <summary>Seconds the fee badge flashes red after a World line could not be paid.</summary>
    public const float FeeRefusalFlashSeconds = 1.6f;

    /// <summary>Gets or sets the diamonds one World line costs (from the server).</summary>
    public int WorldFee { get; set; }

    /// <summary>Gets the seconds left of the fee badge's red flash (a World line could not be paid).</summary>
    public float FeeRefusalSeconds { get; private set; }

    /// <summary>Gets whether the fee badge shows: the World fee is not zero and the World channel is in use.</summary>
    public bool ShowsWorldFee => this.WorldFee > 0 && (this.IsTyping ? this.InputChannel == ChatChannel.World : this.ActiveTab == ChatTab.World);

    /// <summary>Gets or sets whether the player is in a guild (the Guild tab is dimmed otherwise; ADR-060).</summary>
    public bool InGuild { get; set; }

    /// <summary>Gets or sets whether the player's rank may invite to the guild (the name menu offers Invite; ADR-060).</summary>
    public bool CanInviteToGuild { get; set; }

    /// <summary>Gets the number of entries of the name context menu: Whisper, Block, Trade (ADR-059), Add friend, Invite to party (ADR-101) for officers and the leader, Invite to guild (ADR-060), and last Report.</summary>
    public int MenuItemCount => this.CanInviteToGuild ? 7 : 6;

    /// <summary>Gets the entity network id of the player the menu acts on (Trade needs it; 0 when unknown).</summary>
    public ulong MenuSenderId { get; private set; }

    /// <summary>Gets whether the name context menu is open.</summary>
    public bool IsMenuOpen => this.MenuName.Length > 0;

    /// <summary>Gets the name the context menu acts on (empty when closed).</summary>
    public string MenuName { get; private set; } = string.Empty;

    /// <summary>Gets the context menu's top-left corner.</summary>
    public Vector2 MenuAnchor { get; private set; }

    /// <summary>
    /// Gets how visible a line is over the world: whole for <see cref="IdleFadeSeconds"/> after it arrived, then fading. A
    /// line with an offer still open stays whole.
    /// </summary>
    public float LineAlpha(ChatLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.HasOpenOffer)
        {
            return 1f;
        }

        return _arrivals.TryGetValue(line, out StrongBox<float>? arrived)
            ? Math.Clamp(1f - ((_clock - arrived.Value - IdleFadeSeconds) / FadeSeconds), 0f, 1f)
            : 0f;
    }

    /// <summary>Advances the line ages and the box.</summary>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="hovered">Whether the mouse is over the panel.</param>
    public void Step(float dt, bool hovered)
    {
        float elapsed = Math.Max(0f, dt);
        _clock += elapsed;
        this.CloseExpiredOffers();
        this.FeeRefusalSeconds = Math.Max(0f, this.FeeRefusalSeconds - elapsed);
        this.IsHovered = hovered;
        if (!this.HasBox)
        {
            this.ScrollRows = 0; // the closed chat shows the newest rows, where the box will show them again
        }
        else if (this.ActiveTab == ChatTab.All)
        {
            this.MarkAllRead(); // the All tab shows every line
        }

        this.BoxOpen = this.HasBox
            ? Math.Min(1f, this.BoxOpen + (elapsed / BoxEnterSeconds))
            : Math.Max(0f, this.BoxOpen - (elapsed / BoxLeaveSeconds));
    }

    private void MarkAllRead()
    {
        for (int t = 0; t < ChatTabs.Count; t++)
        {
            this.Log.MarkRead((ChatTab)t);
        }
    }

    private bool HoldsPrivateDraft => this.IsTyping && this.InputChannel == ChatChannel.Whisper && _input.Length > 0;

    /// <summary>Shows a tab, clears its unread count and scrolls to the newest line.</summary>
    /// <param name="tab">The tab.</param>
    public void SelectTab(ChatTab tab)
    {
        this.ActiveTab = tab;
        this.Log.MarkRead(tab);
        this.ScrollRows = 0;
        // A typed whisper stays a whisper: the click shows the other tab and does not move the line to its channel.
        if (!this.HoldsPrivateDraft)
        {
            if (tab is ChatTab.World or ChatTab.Nearby or ChatTab.Guild)
            {
                this.InputChannel = (ChatChannel)(byte)tab;
            }
            else if (tab == ChatTab.Whisper)
            {
                this.AimAtWhisper();
            }
        }
    }

    /// <summary>Adds a received line to the scrollback.</summary>
    /// <param name="line">The line.</param>
    public void Add(ChatLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        // ADR-058 D11: an unpaid World line is a visual cue on the fee badge, not a sentence in the log.
        if (line.NoticeKind == SystemNoticeKind.InsufficientDiamonds)
        {
            this.FlashFeeRefusal();
            return;
        }

        if (line.Channel == ChatChannel.Whisper)
        {
            this.NoteWhisper(line.SenderName);
        }

        int lifetime = line.NoticeId == 0U ? 0 : OfferLifetimes.SecondsOf(line.NoticeKind);
        if (lifetime > 0)
        {
            // Counted from arrival: nothing reads the line under a menu or the death screen.
            DateTimeOffset now = _time.GetUtcNow();
            DateTimeOffset received = line.ReceivedAt ?? now;
            line.ExpiresAt = received.AddSeconds(lifetime);
            line.IsClosed = line.ExpiresAt <= now || this.WasSettled(line, received);
        }

        if (ChatTabs.IsAnswer(line))
        {
            this.LatestAnswer = line;
            this.AnswerCount++;
        }

        this.Log.Add(line, this.ActiveTab);
        _arrivals.GetOrCreateValue(line).Value = _clock;
    }

    /// <summary>Gets whether any offer in the log can still be answered.</summary>
    public bool HasOpenOffer
    {
        get
        {
            for (int i = this.Log.Count - 1; i >= 0; i--)
            {
                if (this.Log[i].HasOpenOffer)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Takes an offer's buttons away: it was answered, expired or settled elsewhere.</summary>
    public void CloseOffer(ChatLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        line.IsClosed = true;
        this.InvalidateRows();
    }

    /// <summary>Closes every open offer of <paramref name="kind"/>, also one that arrived but is not read yet.</summary>
    /// <param name="kind">The kind of offer.</param>
    /// <param name="sender">Who made it (the line's first argument); <see langword="null"/> closes everybody's.</param>
    public void CloseOffers(SystemNoticeKind kind, string? sender = null)
    {
        _settledAt[(kind, sender)] = _time.GetUtcNow();
        for (int i = 0; i < this.Log.Count; i++)
        {
            if (this.Log[i] is { HasOpenOffer: true } line && line.NoticeKind == kind && (sender is null || SenderOf(line) == sender))
            {
                this.CloseOffer(line);
            }
        }
    }

    private bool WasSettled(ChatLine line, DateTimeOffset received) =>
        (_settledAt.TryGetValue((line.NoticeKind, null), out DateTimeOffset all) && received <= all) ||
        (_settledAt.TryGetValue((line.NoticeKind, SenderOf(line)), out DateTimeOffset own) && received <= own);

    // An offer's first argument names who made it.
    private static string SenderOf(ChatLine line) => line.Args.Length > 0 ? line.Args[0] : string.Empty;

    private void CloseExpiredOffers()
    {
        DateTimeOffset now = _time.GetUtcNow();
        for (int i = 0; i < this.Log.Count; i++)
        {
            if (this.Log[i] is { HasOpenOffer: true } line && line.ExpiresAt <= now)
            {
                this.CloseOffer(line);
            }
        }
    }

    /// <summary>Flashes the fee badge red (a World line could not be paid).</summary>
    public void FlashFeeRefusal() => this.FeeRefusalSeconds = FeeRefusalFlashSeconds;

    /// <summary>Remembers the other side of a whisper as the one to reply to.</summary>
    /// <param name="name">The sender of a received whisper, or the recipient of a sent one.</param>
    public void NoteWhisper(string name)
    {
        if (!string.IsNullOrEmpty(name))
        {
            this.ReplyTarget = name;
        }
    }

    /// <summary>Reopens the input line with <paramref name="text"/> (a line that was not sent).</summary>
    /// <param name="text">The text to put back.</param>
    public void RestoreInput(string text)
    {
        this.BeginTyping();
        _ = _input.Clear().Append(text);
        _inputText = _input.ToString();
    }

    /// <summary>Starts typing.</summary>
    public void BeginTyping()
    {
        this.TypingReplyTarget = this.ReplyTarget;
        this.IsTyping = true;
        this.CloseMenu();
    }

    /// <summary>
    /// Opens the input line from the keyboard. On the Whisper tab it answers <see cref="ReplyTarget"/>, and with nobody
    /// to answer it stays a whisper that cannot be sent: it never falls back to a public channel.
    /// </summary>
    public void BeginTypingOnTab()
    {
        if (this.ActiveTab == ChatTab.Whisper)
        {
            this.AimAtWhisper();
        }

        this.BeginTyping();
    }

    /// <summary>
    /// Moves off the Whisper tab when the input line stays open on another channel, so a line typed on that tab is always
    /// private.
    /// </summary>
    public void LeaveWhisperTabFor(ChatChannel channel)
    {
        if (this.ActiveTab == ChatTab.Whisper && channel != ChatChannel.Whisper)
        {
            // The party channel has no tab of its own.
            this.SelectTab(channel is ChatChannel.World or ChatChannel.Nearby or ChatChannel.Guild ? (ChatTab)(byte)channel : ChatTab.All);
            this.InputChannel = channel;
        }
    }

    private void AimAtWhisper()
    {
        // The target a player is already typing to does not move under them.
        if (this.IsTyping && this.InputChannel == ChatChannel.Whisper && this.WhisperTarget.Length > 0)
        {
            return;
        }

        this.InputChannel = ChatChannel.Whisper;
        if (this.ReplyTarget.Length > 0)
        {
            this.WhisperTarget = this.ReplyTarget;
        }
    }

    /// <summary>Opens the chat input pre-filled with a leading slash <c>'/'</c> (ADR-065).</summary>
    public void BeginCommandTyping()
    {
        this.BeginTypingOnTab();
        _ = _input.Clear().Append('/');
        _inputText = "/";
        this.History.ResetNavigation();
    }

    /// <summary>Opens the input line with <c>/report name </c>, leaving the reason to type.</summary>
    public void BeginReport(string name)
    {
        this.BeginCommandTyping();
        this.SetInput($"/report {name} ");
    }

    /// <summary>Replaces the active input buffer without discarding active history navigation.</summary>
    public void SetInput(string text)
    {
        if (!this.IsTyping)
        {
            return;
        }

        string safe = text ?? string.Empty;
        int limit = ChatInputLimit.MaxLength(safe);
        if (safe.Length > limit)
        {
            safe = safe[..limit];
        }

        _ = _input.Clear().Append(safe);
        _inputText = safe;
    }

    /// <summary>Starts typing a whisper to <paramref name="name"/>.</summary>
    /// <param name="name">The target.</param>
    public void BeginWhisper(string name)
    {
        // Words typed for one player are not carried to another.
        if (this.HoldsPrivateDraft && this.WhisperTarget.Length > 0 && !string.Equals(this.WhisperTarget, name, StringComparison.OrdinalIgnoreCase))
        {
            this.CancelTyping();
        }

        this.WhisperTarget = name ?? string.Empty;
        this.InputChannel = ChatChannel.Whisper;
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
        this.InputChannel = ChatChannel.Guild;
        this.BeginTyping();
    }

    /// <summary>Stops typing and drops the typed text.</summary>
    public void CancelTyping()
    {
        this.IsTyping = false;
        _ = _input.Clear();
        _inputText = string.Empty;
        this.History.ResetNavigation();
    }

    /// <summary>Takes the typed text and stops typing.</summary>
    /// <returns>The text.</returns>
    public string TakeInput()
    {
        string text = _inputText;
        this.CancelTyping();
        return text;
    }

    /// <summary>Appends a typed character (IME commits arrive as characters too); control characters are ignored.</summary>
    /// <param name="ch">The character.</param>
    /// <returns><see langword="true"/> when the input changed.</returns>
    public bool AppendChar(char ch)
    {
        if (!this.IsTyping || char.IsControl(ch) || _input.Length >= MaxInputLength)
        {
            return false;
        }

        _ = _input.Append(ch);

        // Vietnamese typed as base letter + combining marks becomes the precomposed letter the font draws.
        string text = _input.ToString();
        if (!char.IsSurrogate(ch) && IsNormalizable(text) && !text.IsNormalized(NormalizationForm.FormC))
        {
            text = text.Normalize(NormalizationForm.FormC);
            _ = _input.Clear().Append(text);
        }

        // The limit is of the line as it would read: a mark that composes into the last letter adds no length.
        if (text.Length > ChatInputLimit.MaxLength(text))
        {
            _ = _input.Clear().Append(_inputText);
            return false;
        }

        _inputText = text;
        this.History.ResetNavigation();
        return true;
    }

    /// <summary>Deletes the last typed letter (a whole text element: a letter with its marks, or a surrogate pair).</summary>
    /// <returns><see langword="true"/> when the input changed.</returns>
    public bool Backspace()
    {
        if (!this.IsTyping || _input.Length == 0)
        {
            return false;
        }

        string text = _input.ToString();
        int lastStart = 0;
        TextElementEnumerator elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            lastStart = elements.ElementIndex;
        }

        _ = _input.Remove(lastStart, _input.Length - lastStart);
        _inputText = _input.ToString();
        this.History.ResetNavigation();
        return true;
    }

    /// <summary>Gets whether <paramref name="text"/> is well-formed UTF-16 (normalization refuses lone surrogates).</summary>
    private static bool IsNormalizable(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                i++;
            }
            else if (char.IsSurrogate(text[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Opens the name context menu.</summary>
    /// <param name="name">The clicked name.</param>
    /// <param name="anchor">The menu's top-left corner.</param>
    /// <param name="senderId">The player's entity network id (0 when unknown).</param>
    public void OpenMenu(string name, Vector2 anchor, ulong senderId = 0UL)
    {
        this.MenuName = name ?? string.Empty;
        this.MenuSenderId = senderId;
        this.MenuAnchor = anchor;
    }

    /// <summary>Closes the name context menu.</summary>
    public void CloseMenu() => this.MenuName = string.Empty;

    /// <summary>Forces the drawn rows to be rebuilt (an offer was answered).</summary>
    public void InvalidateRows() => this.LayoutRevision++;
}
