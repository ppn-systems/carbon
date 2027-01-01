// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.VectorArt;

namespace Carbon.App.Menu;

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
        : this(ResourcePathLocator.Machine(), overlayDirectories, compile)
    {
    }

    public SharedVectorArt(
        ResourceRoots resources,
        IReadOnlyList<string>? overlayDirectories = null,
        Func<IReadOnlyList<string>?, IVectorArtLibrary?>? compile = null)
    {
        _compile = compile ?? (overlays => VectorArtLibrary.LoadOrDefault(resources, overlayDirectories: overlays));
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
    public Task WarmAsync()
    {
        Lazy<IVectorArtLibrary?> art = Volatile.Read(ref _current);
        return Task.Run(() =>
        {
            try
            {
                return art.Value;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // The callers that only warm drop the task, so the failure is logged here.
                Console.Error.WriteLine($"[VectorArt] Compiling the art failed: {ex}");
                throw;
            }
        });
    }

    private Lazy<IVectorArtLibrary?> Create(IReadOnlyList<string>? overlayDirectories) =>
        new(() => _compile(overlayDirectories), LazyThreadSafetyMode.ExecutionAndPublication);
}
