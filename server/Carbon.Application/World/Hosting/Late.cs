// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// Closes a cycle: a feature takes the holder, and whoever builds the other part sets it once it is built.
/// </summary>
/// <typeparam name="T">What is built later.</typeparam>
public sealed class Late<T>
    where T : class
{
    private T? _value;

    /// <summary>Gets what was set.</summary>
    /// <exception cref="InvalidOperationException">It was read before it was set.</exception>
    public T Value => _value ?? throw new InvalidOperationException($"{typeof(T).Name} is read before the world built it.");

    /// <summary>Gets what was set, or <see langword="null"/> where the host runs without it.</summary>
    public T? OrNull => _value;

    /// <summary>Sets it, once.</summary>
    /// <param name="value">The part that has been built.</param>
    /// <exception cref="InvalidOperationException">It is set already.</exception>
    public void Set(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (_value is not null)
        {
            throw new InvalidOperationException($"{typeof(T).Name} is set already.");
        }

        _value = value;
    }
}
