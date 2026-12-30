// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;

namespace Carbon.Desktop.Networking.Player;

/// <summary>A blow, shot or cast at a point: its direction, the locked target, the packet and the swing on record.</summary>
internal sealed class AimedAttack
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly TargetLock _target;
    private readonly GameplayCommandSender _commands;

    /// <summary>Initializes the attack.</summary>
    public AimedAttack(ReplicatedWorld world, LocalAvatar avatar, TargetLock target, GameplayCommandSender commands)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
    }

    /// <summary>Gets where the hero attacks from.</summary>
    public Vector2 Origin => _avatar.Position;

    /// <summary>
    /// Gets the unit vector from the hero to <paramref name="aim"/>, or <paramref name="fallback"/> when they aim at
    /// their own feet.
    /// </summary>
    public Vector2 DirectionTo(Vector2 aim, Vector2 fallback)
    {
        Vector2 delta = aim - _avatar.Position;
        return delta.LengthSquared() > 1e-4f ? Vector2.Normalize(delta) : fallback;
    }

    /// <summary>Sends the attack with what <paramref name="slot"/> names, at the locked target if there is one.</summary>
    public void Send(Vector2 aim, byte slot)
    {
        ulong target;
        lock (_world.Gate)
        {
            target = _target.NetworkId;
        }

        _ = _commands.SendAttackInputAsync(target, aim, slot);
    }

    /// <summary>Puts a swing of the hand on record, so the server's answer to it is taken for the hero's, and sends it.</summary>
    public void Swing(Vector2 aim, byte slot)
    {
        _avatar.RecordSwing(aim, Stopwatch.GetElapsedTime(0).TotalSeconds);
        this.Send(aim, slot);
    }
}
