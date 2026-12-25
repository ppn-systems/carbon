// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>Remembers when the server last changed its mind about the own cast, which the view itself does not say.</summary>
internal sealed class FishingLog
{
    private FishingView _last;
    private float _changedAt;
    private float _outAt = -1f;

    public FishingMoment Note(in FishingView view, float now)
    {
        if (view != _last)
        {
            bool cast = view.IsActive && !_last.IsActive;
            // An end that nobody saw begin has nothing to show.
            bool ended = !view.IsActive && !_last.IsActive;
            _changedAt = ended ? float.NegativeInfinity : now;
            _outAt = cast ? now : view.IsActive ? _outAt : -1f;
            _last = view;
        }

        return new FishingMoment(_last.Phase, now - _changedAt, _outAt < 0f ? -1f : now - _outAt, _last.TileX, _last.TileY, _last.ItemId);
    }
}
