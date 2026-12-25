// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Codec.Options;
using Nalix.Environment.Configuration;

namespace Carbon.Host.Tests;

/// <summary>Sets the process's password cost for one test and puts the previous one back.</summary>
internal sealed class PasswordCost : IDisposable
{
    private readonly int _previous = Options.Pbkdf2Iterations;

    public PasswordCost(int rounds) => this.Set(rounds);

    private static SecurityOptions Options => ConfigurationManager.Instance.Get<SecurityOptions>();

    public void Set(int rounds) => Options.Pbkdf2Iterations = rounds;

    public void Dispose() => this.Set(_previous);
}
