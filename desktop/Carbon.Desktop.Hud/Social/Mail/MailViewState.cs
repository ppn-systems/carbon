// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Mail;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>Client-only state of the mail window: tab, opened letter, what is written and what waits for a second click.</summary>
public sealed class MailViewState
{
    /// <summary>Digits of the most gold one letter carries.</summary>
    public const int MaxDigits = 9;

    private readonly int[] _attached = [-1, -1, -1, -1];
    private readonly ItemSlot[] _pieces = new ItemSlot[MailLimits.MaxItems];

    internal MailLabels Labels { get; } = new();

    internal MailMoments Moments { get; } = new();

    /// <summary>Gets the recipient box.</summary>
    public TextFieldBuffer Recipient { get; } = new(MailLimits.MaxNameLength);

    /// <summary>Gets the message box.</summary>
    public TextFieldBuffer Message { get; } = new(MailLimits.MaxTextLength);

    /// <summary>Gets the gold box.</summary>
    public TextFieldBuffer Gold { get; } = new(MaxDigits, TextLetters.Digits);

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

    /// <summary>Gets whether something is attached.</summary>
    public bool HasAttachments => _attached.AsSpan().ContainsAnyExcept(-1);

    /// <summary>Attaches a bag slot, or takes it off when it is attached; a fifth one is ignored.</summary>
    /// <param name="bagSlot">Bag slot.</param>
    /// <param name="piece">What the slot holds now, remembered to tell whether it still does.</param>
    public void Toggle(int bagSlot, in ItemSlot piece)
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
            _pieces[free] = piece;
        }
    }

    /// <summary>Takes the stack of place <paramref name="index"/> off.</summary>
    public void Detach(int index) => _attached[index] = -1;

    /// <summary>Takes off every place whose bag slot no longer holds the item that was attached; its amount may change.</summary>
    /// <param name="bag">The bag as it is now.</param>
    public void LetGo(ReadOnlySpan<ItemSlot> bag)
    {
        for (int i = 0; i < _attached.Length; i++)
        {
            int slot = _attached[i];
            if (slot >= 0 && !SamePiece((uint)slot < (uint)bag.Length ? bag[slot] : ItemSlot.Empty, in _pieces[i]))
            {
                _attached[i] = -1;
                this.ConfirmSend = false;
                this.Touch();
            }
        }
    }

    private static bool SamePiece(in ItemSlot now, in ItemSlot then) =>
        !now.IsEmpty && now.ItemId == then.ItemId && now.UpgradeLevel == then.UpgradeLevel && now.InstanceId == then.InstanceId &&
        now.Enchantments == then.Enchantments && now.Sockets == then.Sockets;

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

    /// <summary>Back to the inbox with nothing pending; the unsent letter stays.</summary>
    public void Reset()
    {
        this.Tab = MailTab.Inbox;
        this.Selected = 0UL;
        this.Blur();
        this.ConfirmSend = false;
        this.Moments.Reset();
        this.Touch();
    }
}
