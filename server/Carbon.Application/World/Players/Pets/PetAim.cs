// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Players.Pets;

/// <summary>Whom a pet fights: what its owner struck, who struck its owner, and the one it goes for.</summary>
internal sealed class PetAim
{
    private Entity _struck;
    private ulong _struckUntil;
    private Entity _attacker;
    private ulong _attackerUntil;
    private ulong _nextBite;
    private ulong _nextHurt;

    /// <summary>Gets the monster the pet goes for.</summary>
    public Entity Engaged { get; private set; }

    /// <summary>Gets whether the pet's own bite is being resolved, so it does not count as the owner's blow.</summary>
    public bool IsBiting { get; private set; }

    /// <summary>The owner struck <paramref name="monster"/>.</summary>
    public void NoteStruck(Entity monster, ulong until)
    {
        _struck = monster;
        _struckUntil = until;
    }

    /// <summary><paramref name="monster"/> struck at the owner.</summary>
    public void NoteAttacker(Entity monster, ulong until)
    {
        _attacker = monster;
        _attackerUntil = until;
    }

    /// <summary>Gets what the owner struck, while the pet remembers it.</summary>
    public Entity StruckAt(ulong tick) => _struckUntil > tick ? _struck : Entity.Null;

    /// <summary>Gets who struck at the owner, while the pet remembers it.</summary>
    public Entity AttackerAt(ulong tick) => _attackerUntil > tick ? _attacker : Entity.Null;

    /// <summary>Goes for <paramref name="monster"/>; a new one cannot hurt the pet before <paramref name="firstHurtTick"/>.</summary>
    public void Engage(Entity monster, ulong firstHurtTick)
    {
        if (monster != this.Engaged)
        {
            this.Engaged = monster;
            _nextHurt = firstHurtTick;
        }
    }

    /// <summary>Goes for nothing.</summary>
    public void Disengage() => this.Engaged = Entity.Null;

    /// <summary>Gets whether the engaged monster may hurt the pet now.</summary>
    public bool CanBeHurt(ulong tick) => tick >= _nextHurt;

    /// <summary>Waits until <paramref name="nextTick"/> for the next hit on the pet.</summary>
    public void Hurt(ulong nextTick) => _nextHurt = nextTick;

    /// <summary>Gets whether the pet may bite now.</summary>
    public bool CanBite(ulong tick) => tick >= _nextBite;

    /// <summary>Starts a bite; the next one waits until <paramref name="nextTick"/>.</summary>
    public void BeginBite(ulong nextTick)
    {
        _nextBite = nextTick;
        this.IsBiting = true;
    }

    /// <summary>The bite is resolved.</summary>
    public void EndBite() => this.IsBiting = false;
}
