// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items;
using Carbon.Desktop.Hud.Social;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>Client-only state of the mail window: tab, opened letter, what is written and what waits for a second click.</summary>
public sealed class MailViewState
{
    /// <summary>Digits of the most gold one letter carries.</summary>
    public const int MaxDigits = 9;

    private readonly int[] _attached = [-1, -1, -1, -1];

    /// <summary>Gets the window's cached strings.</summary>
    public MailLabels Labels { get; } = new();

    /// <summary>Gets the recipient box.</summary>
    public SocialTextInput Recipient { get; } = new(MailLimits.MaxNameLength);

    /// <summary>Gets the message box.</summary>
    public SocialTextInput Message { get; } = new(MailLimits.MaxTextLength);

    /// <summary>Gets the gold box.</summary>
    public SocialTextInput Gold { get; } = new(MaxDigits);

    /// <summary>Gets or sets the tab shown.</summary>
    public MailTab Tab { get; set; }

    /// <summary>Gets or sets the opened letter, or 0.</summary>
    public ulong Selected { get; set; }

    /// <summary>Gets or sets whether the send button was clicked once: postage is not refunded, so it takes two.</summary>
    public bool ConfirmSend { get; set; }

    /// <summary>Gets the bag slot of each attached place, or -1.</summary>
    public ReadOnlySpan<int> Attached => _attached;

    /// <summary>Gets whether a text box has the keyboard.</summary>
    public bool IsCapturingText => this.Recipient.IsFocused || this.Message.IsFocused || this.Gold.IsFocused;

    /// <summary>Gets a number that changes whenever something the cached strings show has changed.</summary>
    public int Revision { get; private set; }

    /// <summary>Marks the cached strings as stale.</summary>
    public void Touch() => this.Revision++;

    /// <summary>Attaches a bag slot, or takes it off when it is attached; a fifth one is ignored.</summary>
    public void Toggle(int bagSlot)
    {
        int free = -1;
        for (int i = 0; i < _attached.Length; i++)
        {
            if (_attached[i] == bagSlot)
            {
                _attached[i] = -1;
                return;
            }

            if (free < 0 && _attached[i] < 0)
            {
                free = i;
            }
        }

        if (free >= 0)
        {
            _attached[free] = bagSlot;
        }
    }

    /// <summary>Takes the stack of place <paramref name="index"/> off.</summary>
    public void Detach(int index) => _attached[index] = -1;

    /// <summary>Lets go of the keyboard.</summary>
    public void Blur()
    {
        this.Recipient.IsFocused = false;
        this.Message.IsFocused = false;
        this.Gold.IsFocused = false;
    }

    /// <summary>Empties the new letter.</summary>
    public void ClearLetter()
    {
        this.Recipient.Clear();
        this.Message.Clear();
        this.Gold.Clear();
        _attached.AsSpan().Fill(-1);
        this.ConfirmSend = false;
        this.Touch();
    }

    /// <summary>Back to the inbox with nothing written or pending.</summary>
    public void Reset()
    {
        this.Tab = MailTab.Inbox;
        this.Selected = 0UL;
        this.Blur();
        this.ClearLetter();
    }
}
