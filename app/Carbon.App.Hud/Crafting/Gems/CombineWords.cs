// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.ItemCells;
using Carbon.Economy.Gems;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>The words of the combine tab, built again only when what they say changes.</summary>
internal sealed class CombineWords(IWorldInventoryView inventory)
{
    private (Gem Gem, int Held, int Count, int Rough, int Language, ItemRules? Rules) _key;

    /// <summary>Gets the picked gem with how many are held and how many the next press takes; the last level takes none.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Gets the heading of what the picked gem gives, with its name.</summary>
    public string Now { get; private set; } = string.Empty;

    /// <summary>Gets the heading of what the next gem gives, with its name; empty at the last level.</summary>
    public string Next { get; private set; } = string.Empty;

    public string WeaponNow { get; private set; } = string.Empty;

    public string ArmorNow { get; private set; } = string.Empty;

    public string WeaponNext { get; private set; } = string.Empty;

    public string ArmorNext { get; private set; } = string.Empty;

    /// <summary>Gets the words of the button that combines all, with how many combinations it pays for.</summary>
    public string All { get; private set; } = string.Empty;

    public string Rough { get; private set; } = string.Empty;

    public void Read(ItemRules rules, Gem picked, int held, CombineQuote all, int rough)
    {
        (Gem, int, int, int, int, ItemRules?) key = (picked, held, all.Count, rough, GameText.Current.Version, rules);
        if (_key == key)
        {
            return;
        }

        _key = key;
        TextArg name = new("gem", inventory.Items.GetDisplayName(rules.Gems.ItemOf(picked)));
        TextArg have = new("have", held);
        bool top = picked.Level >= Gem.Levels;
        this.Title = top
            ? GameText.Format("forge.combine.last", name, have)
            : GameText.Format("forge.combine.have", name, have, new TextArg("need", rules.Gems.CombineCount));
        this.Now = Heading("forge.combine.now", inventory.Items.GetDisplayName(rules.Gems.ItemOf(picked)));
        this.Next = top ? string.Empty : Heading("forge.combine.next", inventory.Items.GetDisplayName(rules.Gems.ItemOf(Gem.Of(picked.Kind, picked.Level + 1))));
        this.WeaponNow = Line(rules, picked, inWeapon: true);
        this.ArmorNow = Line(rules, picked, inWeapon: false);
        this.WeaponNext = top ? string.Empty : Line(rules, Gem.Of(picked.Kind, picked.Level + 1), inWeapon: true);
        this.ArmorNext = top ? string.Empty : Line(rules, Gem.Of(picked.Kind, picked.Level + 1), inWeapon: false);
        this.All = all.Count > 0
            ? GameText.Format("forge.combine.all_count", new TextArg("count", all.Count))
            : GameText.Get("forge.combine.all");
        this.Rough = GameText.Format("forge.combine.rough", new TextArg("count", rough));
    }

    private static string Heading(string key, string gem) => $"{GameText.Get(key)}: {gem}";

    private static string Line(ItemRules rules, Gem gem, bool inWeapon) => GameText.Format(
        inWeapon ? "forge.combine.weapon" : "forge.combine.armor", new TextArg("effect", GemText.Effect(rules, gem, inWeapon)));
}
