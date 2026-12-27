// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>loot-row</c>: drops of every kind on a ring round the hero.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class LootRowPreview(PreviewSeed seed) : SamplePreview(seed, shotFrame: 40)
{
    // The drops stand on a ring round the hero: a drop shows its name only within 175 px of the player, and at this
    // radius neighbouring names do not cover each other.
    private const float LootRadius = 80f;
    private const ulong LootNetworkIdBase = 0xF000_0000_0000_0000UL;

    // One drop of each rarity, then a forged one, one reserved for another player and a pile of gold.
    private static readonly (ushort ItemId, byte Upgrade, LootCurrency Currency, int Count, bool Locked)[] s_loot =
    [
        (4, 0, LootCurrency.None, 12, false),
        (3, 0, LootCurrency.None, 1, false),
        (21, 0, LootCurrency.None, 1, false),
        (31, 0, LootCurrency.None, 1, false),
        (187, 0, LootCurrency.None, 1, false),
        (3, 7, LootCurrency.None, 1, false),
        (26, 0, LootCurrency.None, 1, true),
        (0, 0, LootCurrency.Gold, 250, false),
    ];

    protected override void Push(MultiplayerSession client, int frame)
    {
        if (this.Pushed)
        {
            return;
        }

        Vector2 player = client.LocalPlayerInterpolatedPosition;
        for (int i = 0; i < s_loot.Length; i++)
        {
            (ushort itemId, byte upgrade, LootCurrency currency, int count, bool locked) = s_loot[i];
            (float sin, float cos) = MathF.SinCos((-MathF.PI * 7f / 8f) + (i * MathF.Tau / s_loot.Length));
            using EntityEnteredViewEvent spawn = new()
            {
                NetworkId = LootNetworkIdBase + (ulong)i,
                Kind = EntityKind.LootDrop,
                ArchetypeId = itemId,
                PositionX = player.X + (cos * LootRadius),
                PositionY = player.Y + (sin * LootRadius),
                Radius = 8f,
                CurrentHealth = 1f,
                MaxHealth = 1f,
                LootCount = count,
                WeaponUpgradeLevel = upgrade,
                LootCurrency = currency,
                LootOwnerNetworkId = locked ? LootNetworkIdBase : 0UL,
                LootProtectionMs = locked ? 600_000U : 0U,
            };
            client.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
        }

        this.Pushed = true;
    }
}
