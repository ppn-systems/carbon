// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.ItemCells;
using Carbon.Contracts.Items.Inventory;
using Carbon.Economy.Gems;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>The words of the gem tab, built again only when what they say changes.</summary>
internal sealed class GemWords
{
    private (GemPlan Plan, Gem Gem, int Held, int Language, ItemRules? Rules) _key;

    public string Name { get; private set; } = string.Empty;

    /// <summary>Gets what each socket holds.</summary>
    public string[] Sockets { get; } = [string.Empty, string.Empty];

    /// <summary>Gets how many of a loose gem are carried.</summary>
    public string Held { get; private set; } = string.Empty;

    /// <summary>Gets what the action will do.</summary>
    public string Effect { get; private set; } = string.Empty;

    public string Button { get; private set; } = string.Empty;

    /// <summary>Gets the name of the kind the shelf shows.</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Gets how many gems of that kind the bag holds.</summary>
    public string Carried { get; private set; } = string.Empty;

    public void Read(ItemRules rules, IWorldInventoryView inventory, in GemPlan plan, Gem shown, int held)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);
        (GemPlan, Gem, int, int, ItemRules?) key = (plan, shown, held, GameText.Current.Version, rules);
        if (_key == key)
        {
            return;
        }

        _key = key;
        this.Kind = shown.IsValid ? GameText.Get(KindKey(shown.Kind)) : string.Empty;
        this.Carried = GameText.Format("forge.socket.carried", new TextArg("count", held));
        this.Name = plan.Target.IsEmpty ? string.Empty : inventory.Items.GetDisplayName(plan.Target.ItemId);
        this.Held = string.Empty;
        this.Effect = string.Empty;
        this.Button = plan.Target.IsEmpty ? string.Empty : GameText.Get(plan.Action switch
        {
            SocketAction.Remove => "forge.socket.remove",
            SocketAction.Combine or SocketAction.CombineAll => "forge.socket.combine",
            SocketAction.Cut => "forge.socket.cut",
            SocketAction.Insert or _ => "forge.socket.insert",
        });
        if (plan.Target.IsEmpty)
        {
            return;
        }

        if (plan.Sockets > 0)
        {
            this.ReadSockets(rules, in plan, shown);
        }
        else if (plan.Action == SocketAction.Combine && plan.Need > 0)
        {
            this.Held = GameText.Format("forge.socket.have", new TextArg("have", plan.Held), new TextArg("need", plan.Need));
            this.Effect = GameText.Format("forge.socket.combine_into", new TextArg("gem", GemText.Name(rules, plan.Result)));
        }
        else if (plan.Action == SocketAction.Cut)
        {
            this.Held = GameText.Format("forge.socket.rough", new TextArg("count", plan.Held));
            this.Effect = GameText.Get("forge.socket.cut_hint");
        }
    }

    private static string KindKey(GemKind kind) => kind switch
    {
        GemKind.Ruby => "gem.kind.ruby",
        GemKind.Sapphire => "gem.kind.sapphire",
        GemKind.Emerald => "gem.kind.emerald",
        GemKind.Topaz => "gem.kind.topaz",
        GemKind.Amethyst => "gem.kind.amethyst",
        GemKind.Citrine => "gem.kind.citrine",
        GemKind.Aquamarine => "gem.kind.aquamarine",
        GemKind.Pearl => "gem.kind.pearl",
        GemKind.Garnet => "gem.kind.garnet",
        GemKind.Turquoise => "gem.kind.turquoise",
        GemKind.Jade => "gem.kind.jade",
        GemKind.Onyx => "gem.kind.onyx",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    // What the chosen gem will do in this very piece stands in full before anything is paid.
    private void ReadSockets(ItemRules rules, in GemPlan plan, Gem gem)
    {
        bool inWeapon = rules.Items.TryGet(plan.Target.ItemId, out ItemArchetype? def) && def.Category == ItemCategory.Weapon;
        for (int i = 0; i < plan.Sockets && i < this.Sockets.Length; i++)
        {
            Gem set = plan.Target.Sockets[i];
            this.Sockets[i] = set.IsValid ? Describe(rules, set, inWeapon)
                : GameText.Get(plan.Target.Sockets.IsDrilled(i) ? "tooltip.socket_empty" : "forge.socket.not_drilled");
        }

        this.Effect = plan.Action == SocketAction.Remove ? GameText.Get("forge.socket.remove_hint") : Describe(rules, gem, inWeapon);
    }

    private static string Describe(ItemRules rules, Gem gem, bool inWeapon) =>
        GameText.Format("tooltip.socket", new TextArg("gem", GemText.Name(rules, gem)), new TextArg("effect", GemText.Effect(rules, gem, inWeapon)));
}
