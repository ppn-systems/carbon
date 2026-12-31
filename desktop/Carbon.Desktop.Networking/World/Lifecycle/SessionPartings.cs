// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;

namespace Carbon.Desktop.Networking.World.Lifecycle;

/// <summary>
/// Who forgets when: one line for each thing kept, naming the partings it is forgotten at and how. A parting runs the
/// lines that take care of themselves first, without the world's lock, and then the rest in one hold of it, each group in
/// the order it was listed.
/// </summary>
/// <param name="worldGate">The world lock.</param>
internal sealed class SessionPartings(Lock worldGate)
{
    private readonly Lock _worldGate = worldGate ?? throw new ArgumentNullException(nameof(worldGate));
    private readonly List<Line> _free = [];
    private readonly List<Line> _locked = [];

    /// <summary>Gets the lines, the ones without the lock first, as they run.</summary>
    public IReadOnlyList<(string Who, Partings At)> Lines
    {
        get
        {
            List<(string Who, Partings At)> lines = [];
            foreach (Line line in _free)
            {
                lines.Add((line.Who, line.At));
            }

            foreach (Line line in _locked)
            {
                lines.Add((line.Who, line.At));
            }

            return lines;
        }
    }

    /// <summary>Lists what forgets without the world's lock, taking its own where it needs one.</summary>
    public SessionPartings Free(string who, Partings at, Action forget)
    {
        ArgumentNullException.ThrowIfNull(forget);
        return this.Free(who, at, (in _) => forget());
    }

    /// <summary>As <see cref="Free(string, Partings, Action)"/>, told where the parting leads.</summary>
    public SessionPartings Free(string who, Partings at, Forgetting forget)
    {
        _free.Add(new Line(who, at, forget));
        return this;
    }

    /// <summary>Lists what is forgotten under the world's lock.</summary>
    public SessionPartings Locked(string who, Partings at, Action forgetLocked)
    {
        ArgumentNullException.ThrowIfNull(forgetLocked);
        return this.Locked(who, at, (in _) => forgetLocked());
    }

    /// <summary>As <see cref="Locked(string, Partings, Action)"/>, told where the parting leads.</summary>
    public SessionPartings Locked(string who, Partings at, Forgetting forgetLocked)
    {
        _locked.Add(new Line(who, at, forgetLocked));
        return this;
    }

    /// <summary>Forgets what the parting forgets.</summary>
    public void Part(in Departure departure)
    {
        this.RunFree(in departure);
        lock (_worldGate)
        {
            this.RunLocked(in departure);
        }
    }

    /// <summary>The lines that run without the lock; for a way in that goes on under the hold of the rest.</summary>
    public void RunFree(in Departure departure) => Run(_free, in departure);

    /// <summary>The lines that run under the lock, which the caller holds.</summary>
    public void RunLocked(in Departure departure) => Run(_locked, in departure);

    private static void Run(List<Line> lines, in Departure departure)
    {
        foreach (Line line in lines)
        {
            if ((line.At & departure.Kind) != 0)
            {
                line.Forget(in departure);
            }
        }
    }

    /// <summary>Forgets one thing.</summary>
    internal delegate void Forgetting(in Departure departure);

    private readonly record struct Line(string Who, Partings At, Forgetting Forget);
}
