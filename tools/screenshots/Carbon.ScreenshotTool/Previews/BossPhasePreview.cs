// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>boss-phase</c>: a Glacial Titan beside the hero that drops from full health to two fifths just before the shot.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class BossPhasePreview(PreviewSeed seed) : SamplePreview(seed, ShotFrame)
{
    private const ushort PhaseSpecies = 116;
    private const ulong PhaseNetworkId = 0xF100_0000_0000_0000UL;
    private const int ShotFrame = 90;

    private Vector2? _place;

    protected override void Push(MultiplayerSession client, int frame)
    {
        if (frame is < ShotFrame - 30 or > ShotFrame)
        {
            return;
        }

        float share = frame < ShotFrame ? 1f : 0.4f;
        _place ??= client.LocalPlayerInterpolatedPosition + new Vector2(96f, -48f);
        using EntityEnteredViewEvent boss = new()
        {
            NetworkId = PhaseNetworkId,
            Kind = EntityKind.Monster,
            ArchetypeId = PhaseSpecies,
            MonsterRank = (byte)MonsterRank.Boss,
            PositionX = _place.Value.X,
            PositionY = _place.Value.Y,
            Radius = 16f,
            CurrentHealth = 1000f * share,
            MaxHealth = 1000f,
        };
        client.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(boss);
        this.Pushed = true;
    }
}
