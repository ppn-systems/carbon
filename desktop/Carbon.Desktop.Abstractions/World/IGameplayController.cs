// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Duels;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Repair;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Role-segregated gameplay command dispatch port for movement, combat, harvesting, crafting, and construction (ISP).
/// </summary>
public interface IGameplayController
{
    /// <summary>Advances client simulation, prediction reconciliation, chunk streaming, and interpolation for the frame.</summary>
    void Update(double dt, Vector2 moveDir, bool sprint, bool jump = false);

    /// <summary>
    /// Executes primary attack, structure placement, tool harvest, or consumable action aimed toward
    /// <paramref name="aimWorldPosition"/>; <c>false</c> when nothing of it was sent but perhaps a fishing cast.
    /// </summary>
    bool TryTriggerPrimaryAction(Vector2 aimWorldPosition);

    /// <summary>Gets the requests of the bag and the hotbar (ADR-020).</summary>
    IBagRequests Bag { get; }

    /// <summary>Gets the requests of building: placing, demolishing, doors, repair, the roof mark and who may build.</summary>
    IBuildingRequests Building { get; }

    /// <summary>Gets repairing one item at a station or blacksmith (ADR-028).</summary>
    IRepairSession Repair { get; }

    /// <summary>Gets furnace smelting (ADR-053).</summary>
    IFurnaceSession Smelting { get; }

    /// <summary>Gets the auction house (ADR-086).</summary>
    IAuctionSession Auction { get; }

    /// <summary>Gets mail (ADR-110).</summary>
    IMailSession Mail { get; }

    /// <summary>Gets storage chests (ADR-072).</summary>
    IChestSession Storage { get; }

    /// <summary>Gets player-to-player trade (ADR-059).</summary>
    IPlayerTradeSession PlayerTrade { get; }

    /// <summary>Gets consensual duels (ADR-084).</summary>
    IDuelSession Duels { get; }

    /// <summary>Gets the scheduled guild wars (ADR-097).</summary>
    IGuildWarSession GuildWars { get; }

    /// <summary>Gets the party session (ADR-101).</summary>
    IPartySession Parties { get; }

    /// <summary>Gets chat (ADR-058).</summary>
    IChatSession Chat { get; }

    /// <summary>Gets friends and guilds (ADR-060).</summary>
    ISocialSession Social { get; }

    /// <summary>Gets trading with village traders (ADR-025).</summary>
    ITraderSession Trading { get; }

    /// <summary>Attempts to harvest or damage the nearest natural prop beside the local player.</summary>
    bool TryHarvestNearbyProp();

    /// <summary>Casts active skill <paramref name="skillId"/> toward <paramref name="aimWorldPosition"/>.</summary>
    bool TryCastSkill(ushort skillId, Vector2 aimWorldPosition);

    /// <summary>Requests toggling Creative Mode flight and terrain/entity no-clip (ADR-078).</summary>
    bool TrySetCreativeFlight(bool isFlying);

    /// <summary>
    /// Asks the server to pick up a ground loot drop. The caller picks the drop
    /// (<see cref="Interaction.InteractionTargeting.SelectNearest"/>); the server checks the range and the loot lock.
    /// </summary>
    bool TryPickupLoot(ulong lootNetworkId);

    /// <summary>Sets or clears the locked target network ID (<c>0</c> clears lock).</summary>
    void SetLockedTarget(ulong networkId);

    /// <summary>Selects or cycles the nearest alive hostile monster within <paramref name="maxRange"/> world units.</summary>
    bool CycleNearestHostileTarget(float maxRange = 340f);

    /// <summary>Allocates potential points to an attribute (ADR-080).</summary>
    bool TryAllocateCharacterPoint(PointAllocationKind kind, ushort targetId, ushort amount = 1);

    /// <summary>Consumes one attribute-reset elixir from the backpack and refunds 100% of spent Potential (ADR-081).</summary>
    bool TryRespecAttributes();

    /// <summary>Starts, skips with Diamonds, or cancels timed skill training at a Skill Master NPC (ADR-080).</summary>
    bool TrySkillTraining(ulong npcNetworkId, ushort skillId, SkillTrainingOp operation);

    /// <summary>Assigns or clears an active skill bar slot (<c>0..4</c>) (ADR-048).</summary>
    bool TryEquipSkillSlot(byte slotIndex, ushort skillId);

    /// <summary>
    /// Asks the server to rest (sleep in a nearby bed, otherwise sit) or, when already resting, to stand up (ADR-018).
    /// </summary>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TryToggleRest();

    /// <summary>
    /// Requests boarding a world portal or Skyhaven airship balloon dock (ADR-050).
    /// </summary>
    System.Threading.Tasks.Task RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY);
}
