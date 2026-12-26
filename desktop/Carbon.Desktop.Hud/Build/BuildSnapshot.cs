// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Hud.Build;

/// <summary>
/// One frame's answers about the pieces on show: whether each can be built and paid for, and what the piece under the
/// mouse, or else the chosen one, costs and how much of it the player has.
/// </summary>
internal sealed class BuildSnapshot
{
    public const int MaxCosts = 4;

    private readonly bool[] _hammer = new bool[16];
    private readonly bool[] _materials = new bool[16];
    private readonly int[] _carried = new int[MaxCosts];
    private readonly int[] _stored = new int[MaxCosts];

    public BuildPieceList Pieces { get; } = new();

    /// <summary>Gets the piece the strip is about, or <see langword="null"/>.</summary>
    public StructureDefinition? Inspected { get; private set; }

    public bool InspectedHasHammer { get; private set; }

    public bool HasHammer(int card) => card < _hammer.Length && _hammer[card];

    public bool HasMaterials(int card) => card < _materials.Length && _materials[card];

    public int Carried(int cost) => _carried[cost];

    public int Stored(int cost) => _stored[cost];

    /// <summary>Gets whether building costs nothing (Creative Mode, ADR-078).</summary>
    public bool FreeBuild { get; private set; }

    public void Refresh(
        IWorldConstructionView construction, IWorldInventoryView inventory, BuildPaletteState state, in RectangleF panel, Vector2? mouse,
        bool freeBuild)
    {
        this.FreeBuild = freeBuild;
        this.Inspected = null;
        if (construction.StructureDefinitions is not { } catalog)
        {
            this.Pieces.Clear();
            return;
        }

        if (state.IsOrdersTabSelected)
        {
            this.Pieces.Clear();
            return;
        }

        this.Pieces.Collect(catalog, state.ActiveCategory, state.CategoryPage, Math.Min(_hammer.Length, BuildPaletteLayout.CardsPerPage(in panel)));
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        StructureDefinition? hovered = null;
        for (int i = 0; i < this.Pieces.Shown.Count; i++)
        {
            StructureDefinition piece = this.Pieces.Shown[i];
            _hammer[i] = this.CanBuild(inventory, slots, piece);
            _materials[i] = freeBuild || BuildStock.Covers(inventory, slots, piece.Cost);
            if (mouse is { } at && BuildPaletteLayout.GetCardRect(in panel, i).Contains(at))
            {
                hovered = piece;
            }
        }

        if (hovered is null && state.ToolMode == BuildToolMode.Place && catalog.TryGet(state.SelectedStructure, out StructureDefinition chosen))
        {
            hovered = chosen;
        }

        if (hovered is not { } inspected)
        {
            return;
        }

        this.Inspected = inspected;
        this.InspectedHasHammer = this.CanBuild(inventory, slots, inspected);
        for (int c = 0; c < Math.Min(MaxCosts, inspected.Cost.Count); c++)
        {
            _carried[c] = BuildStock.Carried(inventory, slots, inspected.Cost[c].ItemId);
            _stored[c] = BuildStock.Stored(inventory, inspected.Cost[c].ItemId);
        }
    }

    private bool CanBuild(IWorldInventoryView inventory, ReadOnlySpan<ItemSlot> slots, StructureDefinition piece) =>
        inventory.Items.Rules.CanPlaceStructure(slots, inventory.SelectedHotbarSlot, piece.Type, piece.ToolTier, this.FreeBuild);
}
