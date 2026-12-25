// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.CompilerServices;
using Nalix.Codec.Options;
using Nalix.Environment.Configuration;

namespace Carbon.Testing;

/// <summary>
/// Makes password hashing cheap for the whole test process. The count is one setting of the process and is not stored
/// with a hash, so it is set once, before any test runs; a test that changed it would break the sign-ins of the others.
/// </summary>
internal static class TestPasswordCost
{
    private const int Iterations = 1_000;

    [ModuleInitializer]
    internal static void Apply()
    {
        ConfigurationManager.Instance.Get<SecurityOptions>().Pbkdf2Iterations = Iterations;
        ConfigurationManager.Instance.MarkManuallyConfigured<SecurityOptions>();
    }
}
