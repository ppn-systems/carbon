// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>Mutable UI navigation state for the <c>[J]</c> Codex &amp; Cosmetic Wardrobe modal (ADR-079).</summary>
public sealed class CodexModalState
{
    /// <summary>Gets or sets the active tab.</summary>
    public CodexModalTab ActiveTab { get; set; } = CodexModalTab.Bestiary;

    /// <summary>Gets or sets the active Bestiary filter chip.</summary>
    public CodexBestiaryFilter BestiaryFilter { get; set; } = CodexBestiaryFilter.All;

    /// <summary>Gets or sets the selected Bestiary archetype ID (0 = auto-select first visible).</summary>
    public ushort SelectedMonsterArchetypeId { get; set; }

    /// <summary>Gets or sets the Bestiary list scroll offset in rows.</summary>
    public int BestiaryScrollRow { get; set; }

    /// <summary>Gets or sets the selected Biome index (<c>0..15</c>).</summary>
    public int SelectedBiomeIndex { get; set; }

    /// <summary>Gets or sets the selected Compendium item ID (0 = auto-select first).</summary>
    public ushort SelectedCompendiumItemId { get; set; }

    /// <summary>Gets or sets the Compendium grid scroll row.</summary>
    public int CompendiumScrollRow { get; set; }

    /// <summary>Gets or sets the active Wardrobe slot index (<c>0..3</c> = Head/Chest/Legs/Feet).</summary>
    public byte SelectedWardrobeSlotIndex { get; set; } = CosmeticSlotIds.HeadSlotIndex;

    /// <summary>Gets or sets the Wardrobe item picker scroll row.</summary>
    public int WardrobePickerScrollRow { get; set; }

    /// <summary>Gets or sets the Wardrobe title list scroll row.</summary>
    public int WardrobeTitleScrollRow { get; set; }

    /// <summary>Resets transient scroll offsets when reopening the modal.</summary>
    public void ResetScrolls()
    {
        this.BestiaryScrollRow = 0;
        this.CompendiumScrollRow = 0;
        this.WardrobePickerScrollRow = 0;
        this.WardrobeTitleScrollRow = 0;
    }
}
