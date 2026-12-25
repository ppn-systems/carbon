// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The server's pushes about the own wallet and stats, and the announcements of upgrades.</summary>
internal sealed class LocalStatsSession(
    ReplicatedWorld world,
    LocalAvatar avatar,
    LocalPlayerState local,
    SyncedItemCatalog items,
    InventorySession inventory,
    LocomotionSession locomotion,
    SessionFeedback feedback) : SessionFeature
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    private readonly LocalPlayerState _local = local ?? throw new ArgumentNullException(nameof(local));
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly InventorySession _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
    private readonly LocomotionSession _locomotion = locomotion ?? throw new ArgumentNullException(nameof(locomotion));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));

    /// <summary>Takes a wallet push.</summary>
    public void OnWalletSync(WalletSync pkt)
    {
        lock (_world.Gate)
        {
            // Pushes can be reordered; only apply a newer server sequence (ADR-012).
            _ = _local.ApplyWalletSync(pkt);
        }
    }

    /// <summary>Takes the server's stats and floats the power gained.</summary>
    public void OnPlayerStatsSync(PlayerStatsSync pkt)
    {
        lock (_world.Gate)
        {
            ulong powerGain = _local.ApplyStatsSync(pkt);
            _locomotion.Stamina.SyncCurrent(pkt.CurrentStamina);
            _locomotion.SyncCreativePhysicsLocked();

            Vector2 localPos = _avatar.PositionLocked;

            if (powerGain > 0UL && _inventory.Loaded)
            {
                _feedback.Combat.Add(new CombatFeedbackEvent(
                    localPos + new Vector2(0f, -24f),
                    powerGain,
                    IsCritical: false,
                    IsHeal: true,
                    Label: GameText.Format("hud.xp_gain", new TextArg("amount", PowerNumberFormatter.FormatCompact(powerGain))),
                    IsExperience: true));
            }
        }
    }

    /// <summary>Tells of somebody's upgrade.</summary>
    public void OnEnhancementAnnouncement(EnhancementAnnouncement pkt)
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
        subscriptions.Add(tcp.On<PlayerStatsSync>(this.OnPlayerStatsSync));
        subscriptions.Add(tcp.On<WalletSync>(this.OnWalletSync));
        subscriptions.Add(tcp.On<EnhancementAnnouncement>(this.OnEnhancementAnnouncement));
    }
}
