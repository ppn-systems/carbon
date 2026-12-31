// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>
/// The two things of the mail window that are seen happening: a seal breaking the first time a letter is opened, and the
/// parcel of a claimed letter rising away once the server says it is gone. Times are the window's seconds.
/// </summary>
internal sealed class MailMoments
{
    /// <summary>How long the seal takes to break.</summary>
    public const float OpenSeconds = 0.3f;

    /// <summary>How long the claimed things take to rise and fade.</summary>
    public const float ClaimSeconds = 0.24f;

    private readonly List<ItemSlot> _taken = new(4);
    private ulong _opening;
    private float _openedAt = float.NaN;
    private ulong _asked;
    private ulong _leaving;
    private float _claimedAt = float.NaN;

    /// <summary>Gets the letter whose claim was seen done, or 0.</summary>
    public ulong Claimed { get; private set; }

    /// <summary>Gets what the claimed letter held.</summary>
    public IReadOnlyList<ItemSlot> Taken => _taken;

    /// <summary>Gets the gold the claimed letter held.</summary>
    public long TakenGold { get; private set; }

    /// <summary>Takes that the player opened a letter that was still sealed.</summary>
    public void Open(ulong letter)
    {
        _opening = letter;
        _openedAt = float.NaN;
    }

    /// <summary>Takes that the things of <paramref name="letter"/> were asked for.</summary>
    public void Claim(MailEntry letter)
    {
        ArgumentNullException.ThrowIfNull(letter);
        _asked = letter.Id;
        _taken.Clear();
        for (int i = 0; i < letter.Items.Count; i++)
        {
            _taken.Add(letter.Items[i]);
        }

        this.TakenGold = letter.Gold;
    }

    /// <summary>Starts and ends what is due, once per frame.</summary>
    public void Follow(MailContents contents, float time)
    {
        ArgumentNullException.ThrowIfNull(contents);
        if (_opening != 0UL && float.IsNaN(_openedAt))
        {
            _openedAt = time;
        }
        else if (_opening != 0UL && !(time - _openedAt < OpenSeconds))
        {
            _opening = 0UL;
        }

        for (int i = 0; _asked != 0UL && i < contents.Letters.Count; i++)
        {
            if (contents.Letters[i].Id == _asked && !contents.Letters[i].HasContents)
            {
                this.Claimed = _asked;
                _asked = 0UL;
                _claimedAt = time;
                _leaving = this.Claimed;
            }
        }

        if (_leaving != 0UL && !(time - _claimedAt < ClaimSeconds))
        {
            _leaving = 0UL;
        }
    }

    /// <summary>
    /// Gets whether the parcel of <paramref name="letter"/> was asked for and has not yet left the page: what takes its place
    /// is not there to be pressed.
    /// </summary>
    public bool IsTaking(ulong letter) => letter != 0UL && (letter == _asked || letter == _leaving);

    /// <summary>Gets whether the seal of <paramref name="letter"/> is breaking on screen.</summary>
    public bool IsOpening(ulong letter) => _opening == letter && letter != 0UL && !float.IsNaN(_openedAt);

    /// <summary>Gets how far the seal of the opening letter has broken, 0 to 1.</summary>
    public float Opening(float time) => Math.Clamp((time - _openedAt) / OpenSeconds, 0f, 1f);

    /// <summary>Gets how far the claimed things have risen, 0 to 1; 1 once they are gone.</summary>
    public float Rising(float time) => float.IsNaN(_claimedAt) ? 1f : Math.Clamp((time - _claimedAt) / ClaimSeconds, 0f, 1f);

    /// <summary>Ends the breaking of the seal before its time.</summary>
    public void EndOpening() => _opening = 0UL;

    /// <summary>Forgets everything: the window is opened anew.</summary>
    public void Reset()
    {
        _opening = 0UL;
        _asked = 0UL;
        _leaving = 0UL;
        this.Claimed = 0UL;
        _claimedAt = float.NaN;
        _taken.Clear();
    }
}
