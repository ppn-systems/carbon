// Copyright (c) 2026 PPN Systems. All rights reserved.

using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Tests that change the password cost, which is one setting of the whole process, run alone.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PasswordCostTestGroup
{
    public const string Name = "password cost";
}
