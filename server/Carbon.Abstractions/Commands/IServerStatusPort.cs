// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Commands;

/// <summary>The numbers <c>/status</c> prints.</summary>
public interface IServerStatusPort
{
    /// <summary>Returns the status as short lines of <c>name=value</c> pairs.</summary>
    IReadOnlyList<string> DescribeStatus();
}
