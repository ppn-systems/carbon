// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.CompilerServices;
using Carbon.Simulation.ECS;

namespace Carbon.Combat.Attacks;

/// <summary>
/// Fixed-capacity unmanaged set of entities already struck by the current attack, guaranteeing that a multi-tick
/// active window damages each target at most once. Holds up to <see cref="Capacity"/> (<c>16</c>) distinct targets (ADR-048).
/// </summary>
public readonly record struct AttackHitList
{
    /// <summary>Maximum distinct targets one attack can strike.</summary>
    public const int Capacity = 16;

    /// <summary>Number of recorded targets.</summary>
    public byte Count { get; init; }

    private readonly EntityBuffer _items;

    /// <summary>Initializes an <see cref="AttackHitList"/> with up to 4 initial entities (compatibility helper).</summary>
    public AttackHitList(byte count, Entity hit0, Entity hit1, Entity hit2, Entity hit3)
    {
        this.Count = count;
        _items[0] = hit0;
        _items[1] = hit1;
        _items[2] = hit2;
        _items[3] = hit3;
    }

    private AttackHitList(byte count, EntityBuffer items)
    {
        this.Count = count;
        _items = items;
    }

    /// <summary>Gets a value indicating whether no more targets can be recorded.</summary>
    public bool IsFull => this.Count >= Capacity;

    /// <summary>Determines whether <paramref name="entity"/> was already struck.</summary>
    public bool Contains(Entity entity)
    {
        int n = System.Math.Min((int)this.Count, Capacity);
        for (int i = 0; i < n; i++)
        {
            if (_items[i] == entity)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns a copy with <paramref name="entity"/> recorded (or unchanged if already full or present).</summary>
    public AttackHitList With(Entity entity)
    {
        if (this.IsFull || this.Contains(entity))
        {
            return this;
        }

        EntityBuffer items = _items;
        items[this.Count] = entity;
        return new AttackHitList((byte)(this.Count + 1), items);
    }

    [InlineArray(Capacity)]
    private struct EntityBuffer
    {
        private Entity _element0;
    }
}
