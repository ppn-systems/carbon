// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Players.Pets;

/// <summary>The monster a pet holds the attention of, and when it may do so again.</summary>
internal sealed class PetHold
{
    private ulong _nextTick;
    private ulong _until;

    /// <summary>Gets the distracted monster.</summary>
    public Entity Monster { get; private set; }

    /// <summary>Gets whether the pet may distract again.</summary>
    public bool IsReady(ulong tick) => tick >= _nextTick;

    /// <summary>Holds <paramref name="monster"/> until <paramref name="until"/>.</summary>
    public void Take(Entity monster, ulong until, ulong nextTick)
    {
        this.Monster = monster;
        _until = until;
        _nextTick = nextTick;
    }

    /// <summary>Gets whether a held monster's time is up.</summary>
    public bool IsOver(ulong tick) => this.Monster.IsValid && tick >= _until;

    /// <summary>Lets go and returns what was held.</summary>
    public Entity Release()
    {
        Entity monster = this.Monster;
        this.Monster = Entity.Null;
        return monster;
    }
}
