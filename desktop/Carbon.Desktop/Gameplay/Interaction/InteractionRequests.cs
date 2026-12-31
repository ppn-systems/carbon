// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>What the interact key and the door key ask of the server.</summary>
internal sealed class InteractionRequests(
    IHeroRequests hero,
    IBuildingRequests building,
    IFurnaceSession smelting,
    IChestSession storage,
    ITraderSession trading,
    IMailSession mail,
    ISocialSession social)
{
    /// <summary>Asks for the loot drop.</summary>
    public bool TryPickUp(ulong lootNetworkId) => hero.TryPickupLoot(lootNetworkId);

    /// <summary>Asks the trader for its trade.</summary>
    public bool TryTrade(ulong traderNetworkId) => trading.TryOpen(traderNetworkId);

    /// <summary>Asks to open or close the door on the tile.</summary>
    public bool TryToggleDoor(int tileX, int tileY) => building.TryToggleDoor(tileX, tileY);

    /// <summary>Asks to open the furnace on the tile.</summary>
    public bool TryOpenFurnace(int tileX, int tileY) => smelting.TryOpen(tileX, tileY);

    /// <summary>Asks to open the chest on the tile.</summary>
    public bool TryOpenChest(int tileX, int tileY) => storage.TryOpen(tileX, tileY);

    /// <summary>Asks to open the guild's vault.</summary>
    public bool TryOpenGuildVault() => social.Vault.TryOpen();

    /// <summary>Asks to open the mailbox.</summary>
    public bool TryOpenMail() => mail.TryOpen();

    /// <summary>Asks to be taken to <paramref name="targetWorldId"/> through the portal on the tile.</summary>
    public void RequestPortal(string targetWorldId, int tileX, int tileY) => _ = hero.RequestPortalInteractAsync(targetWorldId, tileX, tileY);
}
