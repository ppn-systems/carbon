// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Presence.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>
/// ADR-038 batch 3: <c>EntityDeltaBatchEvent</c>, the hottest S2C packet, carries per entity exactly an id, a position, a
/// velocity and the health, with no dirty-mask byte.
/// </summary>
public sealed class EntityDeltaBatchLayoutTests
{
    private const int BytesPerEntity = sizeof(ulong) + (5 * sizeof(float));

    [Fact]
    public void EntityDeltaBatchEvent_RoundTrip_KeepsEveryColumn()
    {
        using EntityDeltaBatchEvent packet = Batch(2);
        using EntityDeltaBatchEvent copy = EntityDeltaBatchEvent.Deserialize(packet.Serialize());

        Assert.Equal(900UL, copy.ServerTick);
        Assert.Equal(42U, copy.LastProcessedClientTick);
        Assert.Equal(10f, copy.SelfPositionX);
        Assert.Equal(20f, copy.SelfPositionY);
        Assert.Equal(packet.NetworkIds.ToArray(), copy.NetworkIds.ToArray());
        Assert.Equal(packet.PositionsX.ToArray(), copy.PositionsX.ToArray());
        Assert.Equal(packet.PositionsY.ToArray(), copy.PositionsY.ToArray());
        Assert.Equal(packet.VelocitiesX.ToArray(), copy.VelocitiesX.ToArray());
        Assert.Equal(packet.VelocitiesY.ToArray(), copy.VelocitiesY.ToArray());
        Assert.Equal(packet.CurrentHealths.ToArray(), copy.CurrentHealths.ToArray());
    }

    [Fact]
    public void EntityDeltaBatchEvent_EachEntity_CostsOnlyItsIdPositionVelocityAndHealth()
    {
        using EntityDeltaBatchEvent none = Batch(0);
        using EntityDeltaBatchEvent three = Batch(3);

        Assert.Equal(3 * BytesPerEntity, three.Serialize().Length - none.Serialize().Length);
    }

    [Fact]
    public void Version_IsAtLeastOneSinceTheDirtyMasksLeftTheLayout() =>
        Assert.True(WireProtocol.Version >= 1, $"protocol {WireProtocol.Version} still expects EntityDeltaBatchEvent.DirtyMasks");

    private static EntityDeltaBatchEvent Batch(int count)
    {
        ulong[] networkIds = new ulong[count];
        float[] positionsX = new float[count];
        float[] positionsY = new float[count];
        float[] velocitiesX = new float[count];
        float[] velocitiesY = new float[count];
        float[] currentHealths = new float[count];
        for (int i = 0; i < count; i++)
        {
            networkIds[i] = 1000UL + (ulong)i;
            positionsX[i] = i * 1.5f;
            positionsY[i] = i * -2f;
            velocitiesX[i] = i * 0.25f;
            velocitiesY[i] = -i;
            currentHealths[i] = 100f - i;
        }

        return new EntityDeltaBatchEvent
        {
            ServerTick = 900UL,
            LastProcessedClientTick = 42U,
            SelfPositionX = 10f,
            SelfPositionY = 20f,
            NetworkIds = networkIds,
            PositionsX = positionsX,
            PositionsY = positionsY,
            VelocitiesX = velocitiesX,
            VelocitiesY = velocitiesY,
            CurrentHealths = currentHealths,
        };
    }
}
