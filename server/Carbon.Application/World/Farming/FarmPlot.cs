// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;

namespace Carbon.Application.World.Farming;

/// <summary>A farm plot of this world. Times are UTC unix seconds.</summary>
internal sealed class FarmPlot
{
    public required int TileX { get; init; }

    public required int TileY { get; init; }

    public required ulong OwnerId { get; init; }

    public CropKind Crop { get; set; }

    public long PlantedAt { get; set; }

    public long GrownSeconds { get; set; }

    public long SettledAt { get; set; }

    public long WateredUntil { get; set; }

    /// <summary>Whether a roof kept rain off since <see cref="SettledAt"/>. Not saved: the buildings give it back.</summary>
    public bool Roofed { get; set; }

    /// <summary>A sprinkler waters it (ADR-125). Worked out from the structures, never saved.</summary>
    public bool Sprinkled { get; set; }

    /// <summary>
    /// Gets or sets whether a battle broke the structure and it waits to be rebuilt (ADR-113): the crop does not grow and
    /// nobody can tend it. Not stored: the ruin in the chunk says it.
    /// </summary>
    public bool IsBroken { get; set; }
}
