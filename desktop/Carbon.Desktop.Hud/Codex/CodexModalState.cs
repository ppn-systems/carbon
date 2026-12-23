// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Achievements;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>Mutable UI navigation state for the <c>[J]</c> Codex modal (ADR-079).</summary>
public sealed class CodexModalState
{
    /// <summary>Gets or sets the active tab.</summary>
    public CodexModalTab ActiveTab { get; set; } = CodexModalTab.Bestiary;

    /// <summary>Gets or sets the active Bestiary filter chip.</summary>
    public CodexBestiaryFilter BestiaryFilter { get; set; } = CodexBestiaryFilter.All;

    /// <summary>Gets or sets the active Compendium category filter chip.</summary>
    public CodexCompendiumFilter CompendiumFilter { get; set; } = CodexCompendiumFilter.All;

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

    /// <summary>Gets or sets the group the achievements tab shows.</summary>
    public AchievementGroup SelectedAchievementGroup { get; set; } = AchievementGroup.Combat;

    /// <summary>Resets transient scroll offsets when reopening the modal.</summary>
    public void ResetScrolls()
    {
        this.BestiaryScrollRow = 0;
        this.CompendiumScrollRow = 0;
    }
}
