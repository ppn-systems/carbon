// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;

namespace Carbon.Host.Tests;

/// <summary>An in-memory achievement store that can be made to fail or to wait.</summary>
internal sealed class SwitchAchievementStore : IDisposable
{
    private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

    public SwitchAchievementStore()
    {
        _db.BeforeReadHook = () =>
        {
            this.Loads++;
            if (this.LoadFails)
            {
                throw new IOException("down");
            }
        };
        _db.AsyncReadGate = async ct =>
        {
            if (this.LoadGate is { } gate)
            {
                await gate.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };
        _db.BeforeWriteHook = (_, _) =>
        {
            if (this.SaveFails)
            {
                throw new IOException("down");
            }
        };
        _db.AsyncWriteGate = async (_, _, ct) =>
        {
            if (this.SaveGate is { } gate)
            {
                await gate.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };
    }

    public AchievementStore Store => _db.Achievements;

    public AchievementStore Inner => _db.Achievements;

    public bool LoadFails { get; set; }

    public bool SaveFails { get; set; }

    public TaskCompletionSource? LoadGate { get; set; }

    public TaskCompletionSource? SaveGate { get; set; }

    public int Loads { get; private set; }

    public void Dispose() => _db.Dispose();
}
