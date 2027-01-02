// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.Codex.Bestiary;
using Carbon.App.Hud.Codex.Compendium;
using Carbon.App.Hud.Codex.Effects;
using Carbon.App.Ui.Controls.Layout;
using Carbon.Progression.Achievements;

namespace Carbon.App.Hud.Codex;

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

    /// <summary>Gets or sets the selected Biome index (<c>0..15</c>).</summary>
    public int SelectedBiomeIndex { get; set; }

    /// <summary>Gets or sets the chosen place, as its row of the places.</summary>
    public int SelectedPlaceIndex { get; set; }

    /// <summary>Gets or sets which effects the effects tab shows.</summary>
    public CodexEffectsFilter EffectsFilter { get; set; } = CodexEffectsFilter.All;

    /// <summary>Gets or sets the chosen status effect (0 = the first shown).</summary>
    public ushort SelectedEffectId { get; set; }

    /// <summary>Gets or sets the selected Compendium item ID (0 = auto-select first).</summary>
    public ushort SelectedCompendiumItemId { get; set; }

    /// <summary>Gets or sets the group the achievements tab shows.</summary>
    public AchievementGroup SelectedAchievementGroup { get; set; } = AchievementGroup.Combat;

    internal ScrollRange BestiaryScroll { get; } = new();

    internal ScrollRange AtlasScroll { get; } = new();

    internal ScrollRange PlaceScroll { get; } = new();

    /// <summary>Gets the scroll of the chosen place's text, in lines.</summary>
    internal ScrollRange PlaceTextScroll { get; } = new();

    internal ScrollRange EffectScroll { get; } = new();

    /// <summary>Gets the scroll of the chosen effect's text, in lines.</summary>
    internal ScrollRange EffectTextScroll { get; } = new();

    /// <summary>Gets the scroll of the chosen monster's drops, in rows.</summary>
    internal ScrollRange DropScroll { get; } = new();

    /// <summary>Gets the scroll of the chosen item's materials, in rows.</summary>
    internal ScrollRange RecipeScroll { get; } = new();

    /// <summary>Gets the scroll of the compendium grid, in rows.</summary>
    internal ScrollRange CompendiumScroll { get; } = new();

    internal ScrollRange AchievementScroll { get; } = new();

    internal bool RevealChosenItem { get; set; }

    /// <summary>Resets transient scroll offsets when reopening the modal.</summary>
    public void ResetScrolls()
    {
        _ = this.BestiaryScroll.MoveTo(0);
        _ = this.AtlasScroll.MoveTo(0);
        _ = this.PlaceScroll.MoveTo(0);
        _ = this.PlaceTextScroll.MoveTo(0);
        _ = this.EffectScroll.MoveTo(0);
        _ = this.EffectTextScroll.MoveTo(0);
        _ = this.DropScroll.MoveTo(0);
        _ = this.RecipeScroll.MoveTo(0);
        _ = this.CompendiumScroll.MoveTo(0);
        _ = this.AchievementScroll.MoveTo(0);
    }

    /// <summary>Opens the compendium at <paramref name="itemId"/>.</summary>
    internal void ShowItem(ushort itemId)
    {
        this.ActiveTab = CodexModalTab.Compendium;
        this.CompendiumFilter = CodexCompendiumFilter.All;
        this.SelectedCompendiumItemId = itemId;
        this.RevealChosenItem = true;
    }

    /// <summary>Opens the bestiary at <paramref name="archetypeId"/>.</summary>
    internal void ShowMonster(ushort archetypeId)
    {
        this.ActiveTab = CodexModalTab.Bestiary;
        this.BestiaryFilter = CodexBestiaryFilter.All;
        this.SelectedMonsterArchetypeId = archetypeId;
    }
}
