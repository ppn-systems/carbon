// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Reflection;
using Carbon.Abstractions.Persistence;
using Xunit.Sdk;

namespace Carbon.Host.Tests;

/// <summary>
/// One case of a theory on each of <see cref="TestDatabase.Enabled"/>: the provider is the first argument, the values
/// follow it. It stands where <c>[InlineData]</c> would.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class OnEachProviderAttribute(params object[] values) : DataAttribute
{
    public IReadOnlyList<object> Values { get; } = values;

    public override IEnumerable<object[]> GetData(MethodInfo testMethod)
    {
        foreach (DatabaseProvider provider in TestDatabase.Enabled)
        {
            yield return [provider, .. this.Values];
        }
    }
}
