// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Abstractions.World.Construction;

/// <summary>
/// Client-side Architect Build Palette state: tracks the open drawer, category filter, tool mode, selected blueprint,
/// clockwise rotation (<c>[R]</c>), drag draw style, and active drag start coordinates (ADR-046).
/// </summary>
public sealed class BuildPaletteState
{
    /// <summary>Gets or sets whether the Architect Build Palette bar is expanded.</summary>
    public bool IsOpen { get; set; }

    /// <summary>Gets whether the Orders tab (demolish / repair / uninstall / no-roof) is active.</summary>
    public bool IsOrdersTabSelected { get; private set; }

    /// <summary>Gets the active structure category tab.</summary>
    public StructureCategory ActiveCategory { get; private set; } = StructureCategory.Wall;

    /// <summary>Gets the current tool mode.</summary>
    public BuildToolMode ToolMode { get; private set; } = BuildToolMode.None;

    /// <summary>Gets the structure selected for blueprint placement.</summary>
    public StructureKind SelectedStructure { get; private set; } = StructureKind.None;

    /// <summary>Gets or sets the current placement rotation.</summary>
    public StructureRotation Rotation { get; set; } = StructureRotation.North;

    /// <summary>Gets or sets the drag geometry mode.</summary>
    public BuildDrawMode DrawMode { get; set; } = BuildDrawMode.Line;

    /// <summary>Gets or sets whether a drag gesture is currently held in the world.</summary>
    public bool IsDragging { get; set; }

    /// <summary>Gets or sets the world tile X where the drag started.</summary>
    public int DragStartTileX { get; set; }

    /// <summary>Gets or sets the world tile Y where the drag started.</summary>
    public int DragStartTileY { get; set; }

    /// <summary>Gets whether the palette is currently holding an active placement or order tool.</summary>
    public bool HasActiveTool => this.ToolMode != BuildToolMode.None;

    /// <summary>Opens or closes the palette bar; closing also clears the active tool and drag state.</summary>
    public void Toggle()
    {
        if (this.IsOpen)
        {
            this.Close();
        }
        else
        {
            this.IsOpen = true;
        }
    }

    /// <summary>Closes the palette bar and clears any active placement or order tool.</summary>
    public void Close()
    {
        this.IsOpen = false;
        this.ClearTool();
    }

    /// <summary>Clears the active placement/order tool and drag gesture without hiding the palette.</summary>
    public void ClearTool()
    {
        this.ToolMode = BuildToolMode.None;
        this.SelectedStructure = StructureKind.None;
        this.CancelDrag();
    }

    /// <summary>Gets or sets the card page of the active category, for a category with more cards than the palette holds.</summary>
    public int CategoryPage { get; set; }

    /// <summary>Switches to a structure category tab; an order tool is put away.</summary>
    public void SelectCategory(StructureCategory category)
    {
        if (this.ToolMode is not (BuildToolMode.None or BuildToolMode.Place))
        {
            this.ClearTool();
        }

        this.IsOrdersTabSelected = false;
        if (this.ActiveCategory != category)
        {
            this.CategoryPage = 0;
        }

        this.ActiveCategory = category;
    }

    /// <summary>Switches to the orders tab, which arms nothing: a blueprint is put away, and a chosen order stays.</summary>
    public void ShowOrdersTab()
    {
        if (!this.IsOrdersTabSelected)
        {
            this.ClearTool();
            this.IsOrdersTabSelected = true;
        }
    }

    /// <summary>Takes a blueprint in hand: opens the palette on its category, placing, with that category's drawing mode.</summary>
    public void SelectStructure(StructureKind type, StructureCategory category)
    {
        this.IsOpen = true;
        this.IsOrdersTabSelected = false;
        this.ActiveCategory = category;
        this.SelectedStructure = type;
        this.ToolMode = BuildToolMode.Place;
        this.DrawMode = BuildDragPlanner.DefaultDrawModeFor(category);
        this.CancelDrag();
    }

    /// <summary>Activates a non-placement order tool (demolish, repair, uninstall, no-roof).</summary>
    public void SelectOrderTool(BuildToolMode mode)
    {
        this.IsOrdersTabSelected = true;
        this.SelectedStructure = StructureKind.None;
        this.ToolMode = mode;
        this.CancelDrag();
    }

    /// <summary>Cycles the blueprint rotation clockwise (North -&gt; East -&gt; South -&gt; West).</summary>
    public void RotateClockwise() =>
        this.Rotation = (StructureRotation)(((int)this.Rotation + 1) & 0x03);

    /// <summary>
    /// The rotation that the ghost shows and the placement sends for <paramref name="type"/>: the chosen one, or
    /// unturned for a piece that cannot be turned (the server refuses a turned one).
    /// </summary>
    public StructureRotation RotationFor(StructureCatalog? catalog, StructureKind type) =>
        catalog is not null && catalog.TryGet(type, out StructureDefinition definition) && !definition.Rotatable
            ? StructureRotation.North
            : this.Rotation;

    /// <summary>Begins a world drag from (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    public void BeginDrag(int tileX, int tileY)
    {
        this.IsDragging = true;
        this.DragStartTileX = tileX;
        this.DragStartTileY = tileY;
    }

    /// <summary>Cancels any in-flight world drag gesture.</summary>
    public void CancelDrag() => this.IsDragging = false;
}
