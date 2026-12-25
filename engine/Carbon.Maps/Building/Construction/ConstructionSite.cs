// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building.Construction;

/// <summary>
/// A blueprint or frame awaiting materials or work. Anchored on its top-left footprint tile and reserving the
/// whole footprint. Persisted in <see cref="Streaming.Changes.BuildingChanges.Sites"/> of the anchor tile's chunk.
/// </summary>
public sealed class ConstructionSite
{
    /// <summary>Largest allowed footprint side in tiles (fits the packed nibble encoding).</summary>
    public const int MaxFootprintSide = 15;

    // Kept by item, not by the place of the item in the cost list: the cost may change while the site waits (D7 of 227).
    private readonly List<MaterialCost> _delivered = [];

    /// <summary>Initializes a new instance of the <see cref="ConstructionSite"/> class.</summary>
    /// <param name="type">Structure type being built.</param>
    /// <param name="rotation">Placement rotation.</param>
    /// <param name="ownerId">Player id that placed the blueprint (0 = unowned).</param>
    /// <param name="width">Rotated footprint width.</param>
    /// <param name="height">Rotated footprint height.</param>
    public ConstructionSite(StructureKind type, StructureRotation rotation, ulong ownerId, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, MaxFootprintSide);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, MaxFootprintSide);

        this.Type = type;
        this.Rotation = rotation;
        this.OwnerId = ownerId;
        this.Width = width;
        this.Height = height;
        this.Stage = ConstructionStage.Blueprint;
    }

    /// <summary>Gets the structure type being built.</summary>
    public StructureKind Type { get; }

    /// <summary>Gets the placement rotation.</summary>
    public StructureRotation Rotation { get; }

    /// <summary>Gets the owning player id (0 = unowned).</summary>
    public ulong OwnerId { get; }

    /// <summary>Gets the rotated footprint width.</summary>
    public int Width { get; }

    /// <summary>Gets the rotated footprint height.</summary>
    public int Height { get; }

    /// <summary>Gets the current stage (<see cref="ConstructionStage.Blueprint"/> or <see cref="ConstructionStage.Frame"/>).</summary>
    public ConstructionStage Stage { get; internal set; }

    /// <summary>Gets the accumulated construction work points.</summary>
    public float WorkDone { get; internal set; }

    /// <summary>Gets or sets a value indicating whether this site replaces an existing structure atomically on completion.</summary>
    public bool IsReplacement { get; internal set; }

    /// <summary>Gets the number of items something was delivered of.</summary>
    public int DeliveryCount => _delivered.Count;

    /// <summary>Gets one delivery: an item and how much of it lies here.</summary>
    /// <param name="index">0 to <see cref="DeliveryCount"/> - 1.</param>
    /// <returns>The delivery.</returns>
    public MaterialCost DeliveryAt(int index) => _delivered[index];

    /// <summary>Gets whether anything at all was delivered.</summary>
    public bool HasDeliveries => _delivered.Count > 0;

    /// <summary>Gets the delivered quantity of an item.</summary>
    /// <param name="itemId">Item id string.</param>
    /// <returns>Delivered units.</returns>
    public int GetDelivered(string itemId)
    {
        int at = this.IndexOf(itemId);
        return at < 0 ? 0 : _delivered[at].Quantity;
    }

    /// <summary>Gets whether everything <paramref name="definition"/> costs lies here.</summary>
    /// <param name="definition">The definition of <see cref="Type"/>.</param>
    /// <returns><c>true</c> when nothing is missing.</returns>
    public bool IsPaidFor(StructureDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        for (int i = 0; i < definition.Cost.Count; i++)
        {
            if (this.GetDelivered(definition.Cost[i].ItemId) < definition.Cost[i].Quantity)
            {
                return false;
            }
        }

        return true;
    }

    internal void SetDelivered(string itemId, int quantity)
    {
        int at = this.IndexOf(itemId);
        if (quantity <= 0)
        {
            if (at >= 0)
            {
                _delivered.RemoveAt(at);
            }
        }
        else if (at < 0)
        {
            _delivered.Add(new MaterialCost(itemId, quantity));
        }
        else
        {
            _delivered[at] = new MaterialCost(itemId, quantity);
        }
    }

    private int IndexOf(string itemId)
    {
        for (int i = 0; i < _delivered.Count; i++)
        {
            if (string.Equals(_delivered[i].ItemId, itemId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Copies the mutable state of a site with the same shape into this instance without allocating.</summary>
    /// <param name="other">The source site.</param>
    /// <returns><c>false</c> when the shapes differ and nothing was copied.</returns>
    internal bool TryCopyFrom(ConstructionSite other)
    {
        if (other.Type != this.Type || other.Rotation != this.Rotation || other.OwnerId != this.OwnerId ||
            other.Width != this.Width || other.Height != this.Height ||
            other.IsReplacement != this.IsReplacement)
        {
            return false;
        }

        this.Stage = other.Stage;
        this.WorkDone = other.WorkDone;
        _delivered.Clear();
        _delivered.AddRange(other._delivered);
        return true;
    }

    /// <summary>Creates an independent copy (used for persistence snapshots).</summary>
    /// <returns>The copy.</returns>
    public ConstructionSite Clone()
    {
        ConstructionSite copy = new(this.Type, this.Rotation, this.OwnerId, this.Width, this.Height)
        {
            Stage = this.Stage,
            WorkDone = this.WorkDone,
            IsReplacement = this.IsReplacement
        };
        copy._delivered.AddRange(_delivered);
        return copy;
    }
}
