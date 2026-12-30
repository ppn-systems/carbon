// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>
/// Remembers what the view itself does not say: what a fisher's cast was before, when it last changed and whether they
/// have walked off with a catch still in their hands. One per fisher.
/// </summary>
internal sealed class CastLog
{
    private const float WalkedSq = 4f * 4f;

    private FishingView _last;
    private FishingPhase _before;
    private float _changedAt = float.NegativeInfinity;
    private Vector2 _stood;

    public CastReport Note(in FishingView view, Vector2 fisher, float now)
    {
        if (view != _last)
        {
            // An end that nobody saw begin has nothing to show.
            bool unseen = !view.IsActive && !_last.IsActive;
            _before = _last.Phase;
            _changedAt = unseen ? float.NegativeInfinity : now;
            _stood = fisher;
            _last = view;
        }
        else if (_last.Phase == FishingPhase.Caught && Vector2.DistanceSquared(fisher, _stood) > WalkedSq)
        {
            _changedAt = float.NegativeInfinity;
        }

        return new CastReport(_before, _last.Phase, now - _changedAt, _last.TileX, _last.TileY, _last.ItemId, _last.Size);
    }
}
