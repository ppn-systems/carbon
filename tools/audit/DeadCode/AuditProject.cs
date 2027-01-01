// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeadCode;

/// <summary>A compiled project, and what its place in the repository makes of its code.</summary>
/// <param name="Compilation">The bound sources of the project.</param>
/// <param name="ProjectPath">Repository-relative path of the project file.</param>
/// <param name="Name">The project's name, as the report prints it.</param>
internal sealed record AuditProject(Compilation Compilation, string ProjectPath, string Name)
{
    private static readonly string[] s_productRoots = ["contracts/", "engine/", "graphics/", "server/", "app/", "desktop/"];

    /// <summary>Gets whether only tests run this code.</summary>
    public bool IsTest => this.ProjectPath.StartsWith("tests/", StringComparison.Ordinal);

    /// <summary>
    /// Gets whether its symbols are judged. tools/ are not, but what they call is used: the balance simulator and the
    /// benchmarks run engine code.
    /// </summary>
    public bool IsProduct => s_productRoots.Any(r => this.ProjectPath.StartsWith(r, StringComparison.Ordinal));
}
