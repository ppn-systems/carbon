// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Fishing;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>One fisher and the server's word about their line, at the times a test chooses.</summary>
internal sealed class CastStage
{
    public const float Tile = 32f;

    /// <summary>When the cast goes out.</summary>
    public const float CastAt = 10f;

    private readonly CastDirector _director = new();
    private readonly ImpactFeelOptions _feel;
    private readonly int _tileX;
    private readonly int _tileY;

    public CastStage(Vector2 fisher, Vector2 water, ImpactFeelOptions? feel = null)
    {
        this.Fisher = fisher;
        _feel = feel ?? ImpactFeelOptions.Default;
        _tileX = (int)float.Floor(water.X / Tile);
        _tileY = (int)float.Floor(water.Y / Tile);
        _ = this.At(FishingPhase.None, 1f);
    }

    public Vector2 Fisher { get; set; }

    public CastScene At(FishingPhase phase, float time, uint itemId = 0U)
    {
        FishingView view = phase == FishingPhase.None ? default : new FishingView(phase, _tileX, _tileY, itemId);
        return _director.Prepare(in view, this.Fisher, Tile, true, _feel, time);
    }

    /// <summary>Casts, then says <paramref name="phase"/> and looks <paramref name="age"/> seconds later.</summary>
    public CastScene After(FishingPhase phase, float age, uint itemId = 0U)
    {
        _ = this.At(FishingPhase.Waiting, CastAt);
        if (phase == FishingPhase.Waiting)
        {
            return this.At(phase, CastAt + age);
        }

        _ = this.At(phase, CastAt + 6f, itemId);
        return this.At(phase, CastAt + 6f + age, itemId);
    }
}
