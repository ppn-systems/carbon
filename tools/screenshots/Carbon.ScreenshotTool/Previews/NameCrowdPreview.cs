// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Adventures.Achievements.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Desktop.Networking.Achievements;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.Social;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>name-crowd</c>: villagers side by side, an elite, a boss, three players of whom one has a tag and a title, and a
/// villager in front of a wolf. <c>name-crowd-walk</c>: the players and two villagers walk past each other.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
/// <param name="walk">Whether they walk.</param>
internal sealed class NameCrowdPreview(PreviewSeed seed, bool walk) : SamplePreview(seed, shotFrame: 40)
{
    // World units a walker covers in one frame of a series.
    private const float Step = 2.5f;
    private const ulong IdBase = 0xF100_0000_0000_0000UL;
    private const string Tagged = "Linh Nhi";

    // Who stands where, from the hero; the last number is how far one goes in a frame of the walk.
    private static readonly Member[] s_crowd =
    [
        new(EntityKind.Npc, 205, string.Empty, -86f, -46f, 0f),
        new(EntityKind.Npc, 206, string.Empty, -64f, -46f, 0f),
        new(EntityKind.Npc, 212, string.Empty, 26f, -36f, -1f),
        new(EntityKind.Monster, 103, "Frost Wolf", 26f, -70f, 0f),
        new(EntityKind.Monster, 102, "Rock Golem", 96f, -52f, 0f, MonsterRank.Elite),
        new(EntityKind.Monster, 115, "Crimson Overlord", -132f, 42f, 0f, MonsterRank.Boss),
        new(EntityKind.Monster, 101, "Wild Slime", 108f, 34f, 0f, Health: 40f),
        new(EntityKind.Monster, 103, "Frost Wolf", 148f, -4f, 0f, MonsterRank.Veteran),
        new(EntityKind.Player, 0, Tagged, 44f, 30f, -1f),
        new(EntityKind.Player, 0, "Bartholomew Vale", 66f, 36f, -1f),
        new(EntityKind.Player, 0, "Aria", -52f, 34f, 1f, Health: 70f),
    ];

    private bool _named;

    protected override void Push(MultiplayerSession client, int frame)
    {
        if (this.Pushed && !walk)
        {
            return;
        }

        Vector2 player = client.LocalPlayerInterpolatedPosition;
        RemoteEntitySession entities = client.Feature<RemoteEntitySession>();
        float gone = walk ? (frame - 34) * Step : 0f;
        for (int i = 0; i < s_crowd.Length; i++)
        {
            Member who = s_crowd[i];
            using EntityEnteredViewEvent spawn = new()
            {
                NetworkId = IdBase + (ulong)i,
                Kind = who.Kind,
                ArchetypeId = who.Archetype,
                Name = who.Name,
                PositionX = player.X + who.X + (gone * who.Walk),
                PositionY = player.Y + who.Y,
                Radius = who.Rank >= MonsterRank.Boss ? 16f : 7f,
                CurrentHealth = who.Health,
                MaxHealth = 100f,
                Level = 12,
                RaceId = who.Kind == EntityKind.Player ? (ushort)1 : (ushort)0,
                BodyType = who.Name == Tagged ? (byte)1 : (byte)0,
                MonsterRank = who.Rank,
            };
            entities.OnEntityEnteredViewEvent(spawn);
        }

        if (!_named)
        {
            using GuildTagsChangedEvent tags = new() { Tags = [new GuildTagWire { Name = Tagged, Tag = "ASH" }] };
            client.Feature<SocialSession>().OnGuildTagsChangedEvent(tags);
            using PlayerTitlesChangedEvent titles = new() { Titles = [new PlayerTitleWire { Name = Tagged, TitleId = "treasure_seeker" }] };
            client.Feature<AchievementSession>().OnTitles(titles);
            _named = true;
        }

        this.Pushed = true;
    }

    private readonly record struct Member(
        EntityKind Kind, ushort Archetype, string Name, float X, float Y, float Walk, MonsterRank Rank = MonsterRank.Normal, float Health = 100f);
}
