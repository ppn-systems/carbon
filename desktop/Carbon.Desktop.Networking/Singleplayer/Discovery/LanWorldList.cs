// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using Carbon.Contracts.Common.Discovery;
using Carbon.Desktop.Abstractions.Discovery;
using Carbon.Primitives.Net;

namespace Carbon.Desktop.Networking.Singleplayer.Discovery;

/// <summary>
/// The worlds heard lately (ADR-203 D11, D12): at most <see cref="MaxWorlds"/>, at most <see cref="MaxPerSender"/> of one
/// address, none from an address the door of a world would refuse, and each forgotten <see cref="Silence"/> after its last
/// call. A full list takes nothing new, so a flood of calls costs no memory.
/// </summary>
/// <param name="time">What the calls are timed with.</param>
internal sealed class LanWorldList(TimeProvider time)
{
    public const int MaxWorlds = 16;
    public const int MaxPerSender = 4;

    /// <summary>Three calls missed and a little more.</summary>
    public static readonly TimeSpan Silence = TimeSpan.FromSeconds(7);

    private readonly Lock _gate = new();
    private readonly List<Heard> _heard = new(MaxWorlds);
    private IReadOnlyList<LanWorld> _shown = [];
    private bool _changed;

    public void Hear(IPAddress sender, in LanCall call)
    {
        ArgumentNullException.ThrowIfNull(sender);
        if (sender.IsIPv4MappedToIPv6)
        {
            sender = sender.MapToIPv4();
        }

        if (AddressOriginRule.Of(sender) is AddressOrigin.Unreadable or AddressOrigin.Elsewhere)
        {
            return;
        }

        string host = sender.ToString();
        LanWorld world = new(call.Name, host, call.Port, call.Players, call.Capacity, call.WireVersion);
        long now = time.GetTimestamp();
        lock (_gate)
        {
            int ofSender = 0;
            for (int i = 0; i < _heard.Count; i++)
            {
                LanWorld known = _heard[i].World;
                if (known.IsAt(host, call.Port))
                {
                    _changed |= known != world;
                    _heard[i] = new Heard(world, now);
                    return;
                }

                ofSender += string.Equals(known.Host, host, StringComparison.Ordinal) ? 1 : 0;
            }

            if (_heard.Count < MaxWorlds && ofSender < MaxPerSender)
            {
                _heard.Add(new Heard(world, now));
                _changed = true;
            }
        }
    }

    /// <summary>Gets the worlds that still call, in the order first heard; the same list until one of them changes.</summary>
    public IReadOnlyList<LanWorld> Collect()
    {
        lock (_gate)
        {
            for (int i = _heard.Count - 1; i >= 0; i--)
            {
                if (time.GetElapsedTime(_heard[i].At) >= Silence)
                {
                    _heard.RemoveAt(i);
                    _changed = true;
                }
            }

            if (_changed)
            {
                _changed = false;
                LanWorld[] shown = new LanWorld[_heard.Count];
                for (int i = 0; i < shown.Length; i++)
                {
                    shown[i] = _heard[i].World;
                }

                _shown = shown;
            }

            return _shown;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _heard.Clear();
            _shown = [];
            _changed = false;
        }
    }

    private readonly record struct Heard(LanWorld World, long At);
}
