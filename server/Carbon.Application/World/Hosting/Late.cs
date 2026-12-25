// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// Closes a cycle between two features of one world: one takes the holder, the world sets it once the other is built.
/// </summary>
/// <typeparam name="T">The feature that is built later.</typeparam>
internal sealed class Late<T>
    where T : class
{
    private T? _value;

    /// <summary>Gets the feature.</summary>
    /// <exception cref="InvalidOperationException">It was read before it was set.</exception>
    public T Value => _value ?? throw new InvalidOperationException($"{typeof(T).Name} is read before the world built it.");

    /// <summary>Sets the feature, once.</summary>
    /// <param name="value">The feature the world has built.</param>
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
