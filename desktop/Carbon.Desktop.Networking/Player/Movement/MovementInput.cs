// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Networking.Core;

namespace Carbon.Desktop.Networking.Player.Movement;

/// <summary>
/// Which ticks the server hears of: those that move or jump, the one that stops, and one now and then while standing
/// still.
/// </summary>
internal sealed class MovementInput
{
    private const float IdleKeepAliveSeconds = 2.5f;

    private readonly GameplayCommandSender _commands;
    private readonly Func<bool> _isConnected;
    private bool _wasMovingLastTick;
    private float _idleSeconds;

    /// <summary>Initializes the input of a hero who stands.</summary>
    /// <param name="commands">Where the input is sent.</param>
    /// <param name="isConnected">Whether input can be sent now.</param>
    public MovementInput(GameplayCommandSender commands, Func<bool> isConnected)
    {
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _isConnected = isConnected ?? throw new ArgumentNullException(nameof(isConnected));
    }

    /// <summary>Counts a frame towards the next keep-alive.</summary>
    public void Elapse(float fdt) => _idleSeconds += fdt;

    /// <summary>Sends the input of <paramref name="tick"/>, if the server is to hear of it.</summary>
    public void Offer(uint tick, Vector2 moveDir, bool sprinting, bool jump, bool isMoving)
    {
        if ((isMoving || jump || _wasMovingLastTick || _idleSeconds >= IdleKeepAliveSeconds) && _isConnected())
        {
            _wasMovingLastTick = isMoving;
            _idleSeconds = 0f;
            _ = _commands.SendMoveInputAsync(tick, moveDir, sprinting, jump);
        }
    }

    /// <summary>Takes it that the hero stands, so no stop is owed to the server.</summary>
    public void Halt() => _wasMovingLastTick = false;

    /// <summary>Starts over, as on entering a world.</summary>
    public void Restart()
    {
        this.Halt();
        _idleSeconds = 0f;
    }
}
