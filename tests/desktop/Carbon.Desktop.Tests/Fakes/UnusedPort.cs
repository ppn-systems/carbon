// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Reflection;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// A port the code under test is handed and must not use: a window is built with its ports, so handing one over is no
/// use of it, and every call on it fails the test.
/// </summary>
internal static class UnusedPort<T>
    where T : class
{
    public static T Instance { get; } = DispatchProxy.Create<T, FailingProxy>();
}

/// <summary>Fails every call.</summary>
internal class FailingProxy : DispatchProxy
{
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        throw new NotSupportedException($"inventory input must not use {targetMethod?.DeclaringType?.Name}.{targetMethod?.Name}");
}
