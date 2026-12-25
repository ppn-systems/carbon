// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>What is in the hand while an act lasts. The spade and the seeds are pictures only, no items.</summary>
internal static class ActTool
{
    /// <summary>The spade's picture under <c>uiIcons</c>.</summary>
    public const string Spade = "act_spade";

    /// <summary>The hand of seeds under <c>uiIcons</c>.</summary>
    public const string Seeds = "act_seeds";

    /// <summary>The hoe's picture: the item's own is made for a bag, not a hand.</summary>
    public const string Hoe = "act_hoe";

    /// <summary>The axe a structure is taken down with.</summary>
    public const string Axe = "act_axe";

    /// <summary>The can with its spout to the east, so it pours ahead.</summary>
    public const string CanEast = "act_can_east";

    /// <summary>The can with its spout to the west.</summary>
    public const string CanWest = "act_can_west";

    /// <summary>Gets the picture and the item it is (0 for a picture without one); both empty for bare hands.</summary>
    /// <param name="art">The art library.</param>
    /// <param name="items">The item rules.</param>
    /// <param name="kind">The act's animation.</param>
    /// <param name="heldItemId">What the act was done with.</param>
    /// <param name="hammerId">The hammer the actor's bag holds, where it is known; else 0.</param>
    /// <param name="west">Whether the actor is drawn mirrored.</param>
    public static (CompiledItemVectorArt? Art, uint ItemId) Of(
        IVectorArtLibrary art, ItemCatalog items, ActionAnimationKind kind, uint heldItemId, uint hammerId, bool west)
    {
        PlayerAct act = ActAnimations.ActOf(kind);
        string? own = act switch
        {
            PlayerAct.Dig => Spade,
            PlayerAct.Sow => Seeds,
            PlayerAct.Till => Hoe,
            PlayerAct.Fell => Axe,
            PlayerAct.Pour => west ? CanWest : CanEast,
            PlayerAct.Hammer => HammerOf(items, IsHammer(items, heldItemId) ? heldItemId : hammerId),
            PlayerAct.None or PlayerAct.Swing or PlayerAct.Eat or PlayerAct.Drink or PlayerAct.Reach
                or PlayerAct.Pluck or PlayerAct.Kneel or _ => null,
        };
        if (own is not null)
        {
            return art.TryGetUiIcon(own, out CompiledItemVectorArt? picture) ? (picture, 0U) : (null, 0U);
        }

        // A drink is what is drunk.
        uint itemId = act == PlayerAct.Drink ? heldItemId : 0U;
        return itemId != 0U && art.TryGetItem(itemId, out CompiledItemVectorArt? item) ? (item, itemId) : (null, 0U);
    }

    // The head has the tier's colour; an actor whose bag is unknown builds with the wooden one.
    private static string HammerOf(ItemCatalog items, uint hammer) =>
        hammer != 0U && hammer == items.ResolveId("crystal_hammer") ? "act_hammer_crystal"
        : hammer != 0U && hammer == items.ResolveId("iron_hammer") ? "act_hammer_iron"
        : "act_hammer_wood";

    /// <summary>Gets whether <paramref name="itemId"/> is a hammer.</summary>
    public static bool IsHammer(ItemCatalog items, uint itemId) =>
        itemId != 0U && (itemId == items.ResolveId("wood_hammer") || itemId == items.ResolveId("iron_hammer")
            || itemId == items.ResolveId("crystal_hammer"));
}
