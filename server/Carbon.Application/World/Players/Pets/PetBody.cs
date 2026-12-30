// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures.Pets;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Players.Pets;

/// <summary>The entity a pet has in the world while it is out.</summary>
internal sealed class PetBody
{
    /// <summary>Gets the pet that is out, or <see langword="null"/>.</summary>
    public PetRecord? Record { get; private set; }

    /// <summary>Gets its entity.</summary>
    public Entity Entity { get; private set; }

    /// <summary>Gets its network id; 0 while it is away.</summary>
    public ulong NetworkId { get; private set; }

    private byte _level;

    /// <summary>Gets whether the pet is out.</summary>
    public bool IsOut => this.Record is not null;

    /// <summary>Gets whether the entity still stands for <paramref name="record"/> at the level it has now.</summary>
    public bool Shows(PetRecord? record) => ReferenceEquals(this.Record, record) && _level == record?.Level;

    /// <summary>Gives the pet an entity.</summary>
    public void Embody(PetRecord record, Entity entity, ulong networkId)
    {
        this.Record = record;
        this.Entity = entity;
        this.NetworkId = networkId;
        _level = record.Level;
    }

    /// <summary>Forgets the entity.</summary>
    public void Leave()
    {
        this.Record = null;
        this.Entity = Entity.Null;
        this.NetworkId = 0UL;
    }
}
