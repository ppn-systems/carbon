// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Chat;
using Carbon.Contracts.Social;

namespace Carbon.Application.Chat;

/// <summary>
/// One character's block list and mute (ADR-058). What changes before the saved row was read is kept and put on top of
/// it when it arrives; until then there is no record to write. Thread-safe.
/// </summary>
internal sealed class ChatModeration(Guid characterId)
{
    private readonly Lock _gate = new();
    private readonly HashSet<string> _blocked = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _unblockedEarly = new(StringComparer.OrdinalIgnoreCase);
    private readonly ChatRateLimiter _rate = new();
    private bool _muteSetEarly;
    private bool _changedEarly;
    private bool _loaded;

    public Guid CharacterId { get; } = characterId;

    /// <summary>Gets whether the saved row was applied.</summary>
    public bool IsLoaded
    {
        get
        {
            lock (_gate)
            {
                return _loaded;
            }
        }
    }

    /// <summary>Gets whether something was changed that the saved row does not hold yet, because it was never read.</summary>
    public bool HasUnsavedChanges
    {
        get
        {
            lock (_gate)
            {
                return !_loaded && _changedEarly;
            }
        }
    }

    public bool IsBlocking(string name)
    {
        lock (_gate)
        {
            return _blocked.Count > 0 && _blocked.Contains(name);
        }
    }

    public string[] BlockedNames()
    {
        lock (_gate)
        {
            return [.. _blocked];
        }
    }

    /// <summary>Adds a name; <see langword="false"/> when it was on the list.</summary>
    public bool Block(string name)
    {
        lock (_gate)
        {
            _ = _unblockedEarly.Remove(name);
            bool added = _blocked.Add(name);
            _changedEarly |= added && !_loaded;
            return added;
        }
    }

    /// <summary>Removes a name; <see langword="false"/> when the list is known not to hold it.</summary>
    public bool Unblock(string name)
    {
        lock (_gate)
        {
            bool removed = _blocked.Remove(name);
            if (_loaded)
            {
                return removed;
            }

            _changedEarly = true;
            return _unblockedEarly.Add(name) || removed;
        }
    }

    public void Mute(DateTimeOffset until) => this.SetMute(until, muteLevel: null);

    public void Unmute() => this.SetMute(DateTimeOffset.MinValue, muteLevel: 0);

    /// <summary>Decides whether a line may go out (<see cref="ChatRateLimiter.Check"/>).</summary>
    public ChatRateDecision Check(ChatChannel channel, DateTimeOffset now, ChatRules rules, out bool muteStarted, out TimeSpan muteLeft)
    {
        lock (_gate)
        {
            ChatRateDecision decision = _rate.Check(channel, now, rules, out muteStarted);
            muteLeft = _rate.MutedUntil - now;
            _changedEarly |= muteStarted && !_loaded;
            return decision;
        }
    }

    /// <summary>Puts the early changes on top of the saved row.</summary>
    /// <param name="saved">The row, or <see langword="null"/> when there is none.</param>
    /// <returns>Whether the result differs from the row and has to be written.</returns>
    public bool Apply(ChatModerationRecord? saved)
    {
        lock (_gate)
        {
            if (saved is not null)
            {
                for (int i = 0; i < saved.BlockedNames.Count; i++)
                {
                    if (!_unblockedEarly.Contains(saved.BlockedNames[i]))
                    {
                        _ = _blocked.Add(saved.BlockedNames[i]);
                    }
                }

                if (!_muteSetEarly && saved.MutedUntilUtc > _rate.MutedUntil)
                {
                    _rate.Restore(saved.MutedUntilUtc, Math.Max(saved.MuteLevel, _rate.MuteLevel));
                }
            }

            _loaded = true;
            _unblockedEarly.Clear();
            return _changedEarly;
        }
    }

    /// <summary>Gets the row to write, or <see langword="null"/> while the saved one was not read.</summary>
    public ChatModerationRecord? ToRecord()
    {
        lock (_gate)
        {
            return _loaded ? new ChatModerationRecord(this.CharacterId, [.. _blocked], _rate.MutedUntil, _rate.MuteLevel) : null;
        }
    }

    private void SetMute(DateTimeOffset until, byte? muteLevel)
    {
        lock (_gate)
        {
            _rate.Restore(until, muteLevel ?? _rate.MuteLevel);
            _muteSetEarly |= !_loaded;
            _changedEarly |= !_loaded;
        }
    }
}
