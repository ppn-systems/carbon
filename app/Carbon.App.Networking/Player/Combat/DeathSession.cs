// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Networking.Core;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Death.S2C;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.App.Networking.Player.Combat;

/// <summary>
/// The local player's death and respawn request (ADR-031). The server's <see cref="PlayerDiedEvent"/> push opens the death
/// state, and <see cref="TryRequestRespawn"/> sends one <c>RespawnCharacter</c> at a time. When the server accepts it the
/// state closes (it also accepts when the hero already stands); when it refuses, the player may ask again. Packet callbacks and the render thread both touch it, so
/// every member is thread-safe.
/// </summary>
/// <param name="sendRespawnCharacter">Sends a <c>RespawnCharacter</c> and completes with the server's <c>MutationResult</c> status.</param>
/// <param name="resolveMonsterNameKey">Maps a monster archetype id to its name's localization key (<see langword="null"/> when unknown).</param>
/// <param name="canSend">Whether a request can be sent now.</param>
/// <param name="clock">Counts down the dropped loot; the system clock when <see langword="null"/>.</param>
/// <param name="isFelled">Whether the hero lies without having died: a fall the place settles, as in a rift.</param>
internal sealed class DeathSession(
    Func<RespawnMode, Task<OpStatus>> sendRespawnCharacter, Func<ushort, string?> resolveMonsterNameKey, Func<bool> canSend, TimeProvider? clock = null, Func<bool>? isFelled = null)
    : SessionFeature, IDeathSession
{
    private readonly Func<bool>? _isFelled = isFelled;
    private readonly Func<bool> _canSend = canSend ?? throw new ArgumentNullException(nameof(canSend));
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Func<RespawnMode, Task<OpStatus>> _send = sendRespawnCharacter ?? throw new ArgumentNullException(nameof(sendRespawnCharacter));
    private readonly Func<ushort, string?> _monsterNameKey = resolveMonsterNameKey ?? throw new ArgumentNullException(nameof(resolveMonsterNameKey));
    private readonly Lock _gate = new();
    private DeathView? _death;
    private bool _pending;
    private bool _lookingOn;
    private uint _number; // which death this is, so that an answer meant for an earlier one ends nothing

    /// <summary>Gets the current death, or <see langword="null"/> while alive.</summary>
    public DeathView? View
    {
        get
        {
            lock (_gate)
            {
                return _lookingOn ? null : _death;
            }
        }
    }

    /// <inheritdoc/>
    public bool IsDown => this.View is not null || _isFelled?.Invoke() == true;

    /// <summary>Raised on the thread that chose to look on, once the death screen is closed.</summary>
    public event Action? LookedOn;

    /// <inheritdoc/>
    public bool IsLookingOn
    {
        get
        {
            lock (_gate)
            {
                return _lookingOn;
            }
        }
    }

    /// <inheritdoc/>
    public int EndedOnDay
    {
        get
        {
            lock (_gate)
            {
                return _death?.EndedOnDay ?? 0;
            }
        }
    }

    /// <inheritdoc/>
    public bool LookOn()
    {
        lock (_gate)
        {
            if (_death is not { IsFinal: true } || _lookingOn)
            {
                return false;
            }

            _lookingOn = true;
        }

        this.LookedOn?.Invoke();
        return true;
    }

    /// <summary>Gets whether a respawn request is waiting for the server's answer.</summary>
    public bool IsRespawnPending
    {
        get
        {
            lock (_gate)
            {
                return _pending;
            }
        }
    }

    /// <summary>Opens the death state from the server's push.</summary>
    public void OnPlayerDiedEvent(PlayerDiedEvent packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        string? killerKey = packet.Cause == DeathCause.Monster ? _monsterNameKey(packet.KillerArchetypeId) : null;
        lock (_gate)
        {
            LootCountdown? loot = packet.GoldDropped > 0L && packet.LootLifetimeSeconds > 0
                ? new LootCountdown(_clock, _clock.GetTimestamp(), packet.LootLifetimeSeconds)
                : null;
            _death = new DeathView(packet.Cause, packet.KillerArchetypeId, killerKey, Math.Max(0L, packet.GoldDropped), loot, Math.Max(0, packet.ReviveDiamonds),
                Math.Max(0, packet.EndedOnDay));
            _number++;
            _pending = false;
        }
    }

    /// <summary>Sends a respawn request when dead and none is waiting.</summary>
    /// <returns><see langword="true"/> when a request was sent.</returns>
    public bool TryRequestRespawn(RespawnMode mode = RespawnMode.Sanctuary)
    {
        if (!_canSend())
        {
            return false;
        }

        uint number;
        lock (_gate)
        {
            if (_death is not { IsFinal: false } || _pending)
            {
                return false;
            }

            _pending = true;
            number = _number;
        }

        _ = this.SendAndApplyAsync(mode, number);
        return true;
    }

    /// <summary>Forgets the death: a new world entry, and a change of world, start alive.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _death = null;
            _pending = false;
            _lookingOn = false;
        }
    }

    private async Task SendAndApplyAsync(RespawnMode mode, uint number)
    {
        OpStatus status;
        try
        {
            status = await _send(mode).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            status = OpStatus.Invalid;
        }

        lock (_gate)
        {
            if (number != _number)
            {
                return;
            }

            _pending = false;
            if (status == OpStatus.Ok)
            {
                _death = null;
            }
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<PlayerDiedEvent>(this.OnPlayerDiedEvent));
}
