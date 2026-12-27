// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>
/// Answers whether a name is declared, by a referenced assembly first and only then by a source: the production code is
/// in the assemblies, and reading sources takes long.
/// </summary>
internal sealed class DeclaredNames
{
    private readonly Lazy<TypeCatalog> _assemblies;
    private readonly Lazy<TypeCatalog> _sources;
    private readonly IReadOnlySet<string> _packages;

    public DeclaredNames(Lazy<TypeCatalog> assemblies, Lazy<TypeCatalog> sources, IReadOnlySet<string> packages)
    {
        _assemblies = assemblies;
        _sources = sources;
        _packages = packages;
    }

    /// <summary>Whether <paramref name="parts"/> names a namespace, a project, a package, a type or a member.</summary>
    public bool Declares(IReadOnlyList<string> parts)
    {
        string whole = string.Join('.', parts);
        if (_packages.Contains(whole) || this.Any(c => c.HasNamespace(whole)))
        {
            return true;
        }

        // Skip the namespace that qualifies a type: "Carbon.Items.Crafting.BagCraft".
        int start = 0;
        while (start < parts.Count - 1 && this.Any(c => c.HasNamespace(string.Join('.', parts.Take(start + 1)))))
        {
            start++;
        }

        if (start == parts.Count - 1)
        {
            return start == 0 ? this.Any(c => c.HasName(parts[0])) : this.Any(c => c.HasType(parts[start]));
        }

        // The first step is checked against its type; what a longer chain goes through is only known to be declared.
        return this.Any(c => c.HasType(parts[start]))
            && this.HasMember(parts[start], parts[start + 1])
            && parts.Skip(start + 2).All(p => this.Any(c => c.HasName(p)));
    }

    private bool Any(Func<TypeCatalog, bool> holds) => holds(_assemblies.Value) || holds(_sources.Value);

    private bool HasMember(string type, string member) => this.Holds(type, member, _assemblies.Value) || this.Holds(type, member, _sources.Value);

    // Walks the base types of one catalog; a base it does not declare itself is looked up in the assemblies.
    private bool Holds(string type, string member, TypeCatalog from)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        Stack<string> open = new([type, "Object"]);
        while (open.TryPop(out string? next))
        {
            if (!seen.Add(next))
            {
                continue;
            }

            if (from.MembersOf(next).Contains(member))
            {
                return true;
            }

            foreach (string parent in from.BasesOf(next))
            {
                if (from.HasType(parent))
                {
                    open.Push(parent);
                }
                else if (from != _assemblies.Value && this.Holds(parent, member, _assemblies.Value))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
