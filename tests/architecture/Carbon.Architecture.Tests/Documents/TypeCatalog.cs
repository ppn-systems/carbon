// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>Declared types with their members and base types, by simple name. Types of one name are merged.</summary>
internal sealed class TypeCatalog
{
    private readonly Dictionary<string, HashSet<string>> _members = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _bases = new(StringComparer.Ordinal);
    private readonly HashSet<string> _allMembers = new(StringComparer.Ordinal);
    private readonly HashSet<string> _namespaces = new(StringComparer.Ordinal);
    private readonly HashSet<string> _namespaceParts = new(StringComparer.Ordinal);

    public void AddNamespace(string name)
    {
        string[] parts = name.Split('.');
        for (int i = 0; i < parts.Length; i++)
        {
            _namespaces.Add(string.Join('.', parts[..(i + 1)]));
            _namespaceParts.Add(parts[i]);
        }
    }

    public void AddType(string type, IEnumerable<string> members, IEnumerable<string> bases)
    {
        if (!_members.TryGetValue(type, out HashSet<string>? held))
        {
            _members[type] = held = new HashSet<string>(StringComparer.Ordinal);
            _bases[type] = new HashSet<string>(StringComparer.Ordinal);
        }

        foreach (string member in members)
        {
            held.Add(member);
            _allMembers.Add(member);
        }

        _bases[type].UnionWith(bases);
    }

    public void Add(TypeCatalog other)
    {
        foreach (string name in other._namespaces)
        {
            this.AddNamespace(name);
        }

        foreach ((string type, HashSet<string> members) in other._members)
        {
            this.AddType(type, members, other._bases[type]);
        }
    }

    /// <summary>Every type that another one derives from.</summary>
    public IEnumerable<string> AllBases => _bases.Values.SelectMany(static b => b);

    public bool HasNamespace(string name) => _namespaces.Contains(name);

    public bool HasType(string name) => _members.ContainsKey(name);

    public bool HasName(string name) => this.HasType(name) || _allMembers.Contains(name) || _namespaceParts.Contains(name);

    public IEnumerable<string> MembersOf(string type) => _members.TryGetValue(type, out HashSet<string>? held) ? held : [];

    public IEnumerable<string> BasesOf(string type) => _bases.TryGetValue(type, out HashSet<string>? held) ? held : Enumerable.Empty<string>();
}
