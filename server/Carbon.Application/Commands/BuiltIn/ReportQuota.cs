// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>How many reports an account may still send: <see cref="MaxReports"/> within any <see cref="Window"/>.</summary>
public sealed class ReportQuota
{
    /// <summary>The reports one account may send within <see cref="Window"/>.</summary>
    public const int MaxReports = 3;

    private const int PruneAbove = 1024;

    /// <summary>The time <see cref="MaxReports"/> is counted over.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Queue<DateTimeOffset>> _spent = [];

    /// <summary>Initializes a new instance of the <see cref="ReportQuota"/> class.</summary>
    /// <param name="time">Clock (tests pass a fake).</param>
    public ReportQuota(TimeProvider time) => _time = time ?? throw new ArgumentNullException(nameof(time));

    /// <summary>Spends one of the account's reports; <see langword="false"/> when it has none left.</summary>
    public bool TrySpend(Guid accountId)
    {
        DateTimeOffset now = _time.GetUtcNow();
        lock (_gate)
        {
            if (_spent.Count > PruneAbove)
            {
                this.Prune(now);
            }

            if (!_spent.TryGetValue(accountId, out Queue<DateTimeOffset>? spent))
            {
                spent = new Queue<DateTimeOffset>(MaxReports);
                _spent[accountId] = spent;
            }

            while (spent.Count > 0 && now - spent.Peek() >= Window)
            {
                _ = spent.Dequeue();
            }

            if (spent.Count >= MaxReports)
            {
                return false;
            }

            spent.Enqueue(now);
            return true;
        }
    }

    private void Prune(DateTimeOffset now)
    {
        List<Guid> idle = [];
        foreach (KeyValuePair<Guid, Queue<DateTimeOffset>> kvp in _spent)
        {
            if (kvp.Value.Count == 0 || now - kvp.Value.ToArray()[^1] >= Window)
            {
                idle.Add(kvp.Key);
            }
        }

        foreach (Guid id in idle)
        {
            _ = _spent.Remove(id);
        }
    }
}
