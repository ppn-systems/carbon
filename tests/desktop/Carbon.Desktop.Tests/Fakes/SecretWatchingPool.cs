// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using Carbon.Contracts.Identity.Passwords.C2S;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.Tokens.C2S;
using Nalix.Abstractions;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// A pool that looks at a request that carries a password or a token as it comes back, before it resets it. It looks only at the
/// requests taken on the flow that called <see cref="Watch"/>, so a server's decoded copies in the same process, taken
/// on the server's own threads, are left out.
/// </summary>
internal sealed class SecretWatchingPool : IObjectPoolManager
{
    private readonly AsyncLocal<bool> _watching = new();
    private readonly Lock _gate = new();
    private readonly HashSet<object> _watched = new(ReferenceEqualityComparer.Instance);
    private readonly List<(Type Request, string Secrets)> _returned = [];

    /// <summary>Gets each watched request that came back, with the secrets it still held then.</summary>
    public IReadOnlyList<(Type Request, string Secrets)> Returned
    {
        get
        {
            lock (_gate)
            {
                return [.. _returned];
            }
        }
    }

    /// <summary>Watches what is taken from here on by this flow and by what it starts.</summary>
    public void Watch() => _watching.Value = true;

    public T Get<T>()
        where T : IPoolable, new()
    {
        T instance = new();
        if (instance is IPoolRentable rentable)
        {
            rentable.OnRent();
        }

        if (_watching.Value)
        {
            lock (_gate)
            {
                _ = _watched.Add(instance);
            }
        }

        return instance;
    }

    public void Return<T>(T obj)
        where T : IPoolable
    {
        ArgumentNullException.ThrowIfNull(obj);
        string? secrets = obj switch
        {
            AuthLogin login => login.Password,
            AuthRegister register => register.Password,
            PasswordChangeRequest change => string.Concat(change.CurrentPassword, change.NewPassword),
            TokenSignInRequest signIn => signIn.Token.IsZero ? string.Empty : "token",
            RememberTokenRevoke revoke => revoke.Token.IsZero ? string.Empty : "token",
            _ => null,
        };
        lock (_gate)
        {
            if (_watched.Remove(obj) && secrets is not null)
            {
                _returned.Add((obj.GetType(), secrets));
            }
        }

        obj.ResetForPool();
    }

    public int Prealloc<T>(int count)
        where T : IPoolable, new() => 0;

    public bool SetMaxCapacity<T>(int maxCapacity)
        where T : IPoolable => true;

    public string GenerateReport() => throw new NotSupportedException();

    public void WriteReportData(Utf8JsonWriter writer) => throw new NotSupportedException();
}
