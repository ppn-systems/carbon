// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.World.Economy.Trading;

/// <summary>
/// What the merchant's window warns about before a sale: a forged piece and a favourite. An answer is for the pieces and
/// the total it was given to, so a change asks again.
/// </summary>
public sealed class SaleWarnings
{
    private readonly StagedLines<(long Total, int Lines)> _staged;
    private readonly Func<uint, bool>? _isFavorite;
    private (long Total, int Lines)? _enhancedSubject;
    private (long Total, int Lines)? _favoriteSubject;

    internal SaleWarnings(StagedLines<(long Total, int Lines)> staged, Func<uint, bool>? isFavorite)
    {
        _staged = staged;
        _isFavorite = isFavorite;
    }

    /// <summary>Gets whether a line holds an enhanced item whose sale the player has not confirmed yet.</summary>
    public bool NeedsEnhancedConfirm => this.HasEnhanced() && _enhancedSubject != this.Subject();

    /// <summary>Gets whether a line holds a favourite whose sale the player has not confirmed yet.</summary>
    public bool NeedsFavoriteConfirm => this.HasFavorite() && _favoriteSubject != this.Subject();

    internal bool IsFavorite(uint itemId) => _isFavorite?.Invoke(itemId) == true;

    // What an answer about the sale is given to: every staged piece and the total.
    internal (long Total, int Lines) Subject()
    {
        HashCode lines = default;
        for (int i = 0; i < _staged.Count; i++)
        {
            lines.Add(_staged[i]);
        }

        return (_staged.Total, lines.ToHashCode());
    }

    // A line just put in asks again, whatever was answered before.
    internal void Staged(in TradeBasketLine line)
    {
        if (line.IsEnhanced)
        {
            this.ForgetEnhanced();
        }

        if (this.IsFavorite(line.ItemId))
        {
            _favoriteSubject = null;
        }
    }

    // One question covers both warnings.
    internal void Answered(bool favorite)
    {
        _enhancedSubject = this.Subject();
        _favoriteSubject = favorite ? this.Subject() : null;
    }

    internal void ForgetEnhanced() => _enhancedSubject = null;

    internal void Reset()
    {
        _enhancedSubject = null;
        _favoriteSubject = null;
    }

    private bool HasFavorite()
    {
        for (int i = 0; i < _staged.Count; i++)
        {
            if (this.IsFavorite(_staged[i].ItemId))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasEnhanced()
    {
        for (int i = 0; i < _staged.Count; i++)
        {
            if (_staged[i].IsEnhanced)
            {
                return true;
            }
        }

        return false;
    }
}
