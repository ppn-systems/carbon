// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.VectorArt;

namespace Carbon.Desktop.Menu;

/// <summary>
/// The one compiled vector art of the current asset version, shared by the menu backdrop and the game. It is compiled
/// once per version, by whichever thread asks first; others wait for that result.
/// </summary>
internal sealed class SharedVectorArt
{
    private readonly Func<IReadOnlyList<string>?, IVectorArtLibrary?> _compile;
    private Lazy<IVectorArtLibrary?> _current;
    private int _version;

    public SharedVectorArt(
        IReadOnlyList<string>? overlayDirectories = null,
        Func<IReadOnlyList<string>?, IVectorArtLibrary?>? compile = null)
    {
        _compile = compile ?? (static overlays => VectorArtLibrary.LoadOrDefault(overlayDirectories: overlays));
        _current = this.Create(overlayDirectories);
    }

    /// <summary>Gets a number that changes with every <see cref="Reset"/>.</summary>
    public int Version => Volatile.Read(ref _version);

    /// <summary>Gets a value indicating whether <see cref="Value"/> returns without compiling or waiting.</summary>
    public bool IsReady => Volatile.Read(ref _current).IsValueCreated;

    /// <summary>Gets the art, compiling it first when nobody has.</summary>
    public IVectorArtLibrary? Value => Volatile.Read(ref _current).Value;

    /// <summary>Drops the art of the previous asset version; the next request compiles with the new overlays.</summary>
    public void Reset(IReadOnlyList<string>? overlayDirectories)
    {
        Volatile.Write(ref _current, this.Create(overlayDirectories));
        _ = Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Compiles on a worker thread. A failure stays in the task and is thrown again to whoever reads <see cref="Value"/>.
    /// </summary>
    public Task Warm()
    {
        Lazy<IVectorArtLibrary?> art = Volatile.Read(ref _current);
        return Task.Run(() => art.Value);
    }

    private Lazy<IVectorArtLibrary?> Create(IReadOnlyList<string>? overlayDirectories) =>
        new(() =>
        {
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            IVectorArtLibrary? art = _compile(overlayDirectories);
            Console.WriteLine($"[Probe] art.compile_ms {sw.ElapsedMilliseconds} thread={Environment.CurrentManagedThreadId}");
            return art;
        }, LazyThreadSafetyMode.ExecutionAndPublication);
}
