// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player.Inventory;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The server's pushes about the own wallet and stats, and the announcements of upgrades.</summary>
/// <remarks><c>takeStaminaLocked</c> takes the stamina of new stats and puts the body right, under the world lock.</remarks>
internal sealed class LocalStatsSession(
    ReplicatedWorld world,
    LocalAvatar avatar,
    LocalPlayerState local,
    SyncedItemCatalog items,
    InventoryBag bag,
    Action<float> takeStaminaLocked,
    SessionFeedback feedback) : SessionFeature
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    private readonly LocalPlayerState _local = local ?? throw new ArgumentNullException(nameof(local));
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly InventoryBag _bag = bag ?? throw new ArgumentNullException(nameof(bag));
    private readonly Action<float> _takeStaminaLocked = takeStaminaLocked ?? throw new ArgumentNullException(nameof(takeStaminaLocked));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));

    /// <summary>Takes a wallet push.</summary>
    public void OnWalletChangedEvent(WalletChangedEvent pkt)
    {
        lock (_world.Gate)
        {
            // Pushes can be reordered; only apply a newer server sequence (ADR-012).
            _ = _local.Purse.Take(pkt);
        }
    }

    /// <summary>Takes the server's stats and floats the power gained.</summary>
    public void OnPlayerStatsChangedEvent(PlayerStatsChangedEvent pkt)
    {
        lock (_world.Gate)
        {
            ulong powerGain = _local.ApplyStatsSync(pkt);
            _takeStaminaLocked(pkt.CurrentStamina); // and the body that flies or walks by these stats

            Vector2 localPos = _avatar.PositionLocked;

            if (powerGain > 0UL && _bag.HasArrived)
            {
                _feedback.Combat.Add(new CombatFeedbackEvent(
                    localPos + new Vector2(0f, -24f),
                    powerGain,
                    IsCritical: false,
                    IsHeal: true,
                    Label: GameText.Format("hud.xp_gain", TextArg.Compact("amount", powerGain)),
                    IsExperience: true));
            }
        }
    }

    /// <summary>Takes the server's count of the hero's soak in a hot spring.</summary>
    public void OnSoakChangedEvent(SoakChangedEvent pkt)
    {
        lock (_world.Gate)
        {
            _local.Needs.Take(pkt);
        }
    }

    /// <summary>Tells of somebody's upgrade.</summary>
    public void OnEnhancementAnnouncedEvent(EnhancementAnnouncedEvent pkt)
    {
        lock (_world.Gate)
        {
            string item = _items.GetDisplayName(pkt.ItemId);
            string who = string.IsNullOrWhiteSpace(pkt.PlayerName) ? GameText.Get("forge.announce.someone") : pkt.PlayerName;
            if (pkt.Outcome is EnhancementOutcome.Success or EnhancementOutcome.Destroyed)
            {
                _feedback.Notices.Add(HudNotice.Info(GameText.Format(
                    pkt.Outcome == EnhancementOutcome.Success ? "forge.announce.success" : "forge.announce.destroyed",
                    new TextArg("player", who),
                    new TextArg("item", item),
                    new TextArg("level", pkt.Level))));
            }
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<PlayerStatsChangedEvent>(this.OnPlayerStatsChangedEvent));
        subscriptions.Add(tcp.On<WalletChangedEvent>(this.OnWalletChangedEvent));
        subscriptions.Add(tcp.On<SoakChangedEvent>(this.OnSoakChangedEvent));
        subscriptions.Add(tcp.On<EnhancementAnnouncedEvent>(this.OnEnhancementAnnouncedEvent));
    }
}
