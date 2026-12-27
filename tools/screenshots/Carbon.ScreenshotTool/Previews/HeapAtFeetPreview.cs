// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>heap-at-feet</c>: a heap of drops at the hero's feet, and a villager beside them.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class HeapAtFeetPreview(PreviewSeed seed) : SamplePreview(seed, shotFrame: 40)
{
    private const ulong IdBase = 0xF200_0000_0000_0000UL;

    private static readonly (ushort ItemId, byte Upgrade, float X, float Y)[] s_drops =
    [
        (4, 0, -5f, 14f),
        (3, 0, 4f, 16f),
        (21, 0, 0f, 20f),
        (187, 0, 8f, 12f),
        (3, 7, -9f, 19f),
        (31, 0, 2f, 22f),
    ];

    protected override void Push(MultiplayerSession client, int frame)
    {
        if (this.Pushed)
        {
            return;
        }

        Vector2 player = client.LocalPlayerInterpolatedPosition;
        RemoteEntitySession entities = client.Feature<RemoteEntitySession>();
        for (int i = 0; i < s_drops.Length; i++)
        {
            (ushort itemId, byte upgrade, float x, float y) = s_drops[i];
            using EntityEnteredViewEvent drop = new()
            {
                NetworkId = IdBase + (ulong)i,
                Kind = EntityKind.LootDrop,
                ArchetypeId = itemId,
                PositionX = player.X + x,
                PositionY = player.Y + y,
                Radius = 8f,
                CurrentHealth = 1f,
                MaxHealth = 1f,
                LootCount = 1,
                WeaponUpgradeLevel = upgrade,
            };
            entities.OnEntityEnteredViewEvent(drop);
        }

        using EntityEnteredViewEvent villager = new()
        {
            NetworkId = IdBase + 100UL,
            Kind = EntityKind.Npc,
            ArchetypeId = 205,
            PositionX = player.X - 30f,
            PositionY = player.Y + 2f,
            Radius = 7f,
            CurrentHealth = 100f,
            MaxHealth = 100f,
        };
        entities.OnEntityEnteredViewEvent(villager);
        this.Pushed = true;
    }
}
