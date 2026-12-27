// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>Reads what the assemblies the suite references declare, from their metadata and without loading them.</summary>
internal static class AssemblyDeclarations
{
    public static TypeCatalog Read()
    {
        string paths = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        TypeCatalog catalog = new();
        foreach (TypeCatalog one in paths.Split(Path.PathSeparator).AsParallel().Select(ReadOne).ToList())
        {
            catalog.Add(one);
        }

        return catalog;
    }

    private static TypeCatalog ReadOne(string path)
    {
        TypeCatalog catalog = new();
        using PEReader file = new(File.OpenRead(path));
        if (!file.HasMetadata)
        {
            return catalog;
        }

        MetadataReader reader = file.GetMetadataReader();
        foreach (TypeDefinitionHandle handle in reader.TypeDefinitions)
        {
            TypeDefinition type = reader.GetTypeDefinition(handle);
            if (!type.Namespace.IsNil)
            {
                catalog.AddNamespace(reader.GetString(type.Namespace));
            }

            IEnumerable<string> members = type.GetMethods().Select(m => reader.GetString(reader.GetMethodDefinition(m).Name))
                .Concat(type.GetFields().Select(f => reader.GetString(reader.GetFieldDefinition(f).Name)))
                .Concat(type.GetProperties().Select(p => reader.GetString(reader.GetPropertyDefinition(p).Name)))
                .Concat(type.GetEvents().Select(e => reader.GetString(reader.GetEventDefinition(e).Name)))
                .Concat(type.GetNestedTypes().Select(n => Simple(reader.GetString(reader.GetTypeDefinition(n).Name))));
            catalog.AddType(Simple(reader.GetString(type.Name)), members, Base(reader, type.BaseType));
        }

        return catalog;
    }

    private static IEnumerable<string> Base(MetadataReader reader, EntityHandle handle)
    {
        if (!handle.IsNil && handle.Kind == HandleKind.TypeDefinition)
        {
            return [Simple(reader.GetString(reader.GetTypeDefinition((TypeDefinitionHandle)handle).Name))];
        }

        return !handle.IsNil && handle.Kind == HandleKind.TypeReference ? [Simple(reader.GetString(reader.GetTypeReference((TypeReferenceHandle)handle).Name))] : [];
    }

    // "List`1" is written "List<T>" in a document.
    private static string Simple(string name) => name.IndexOf('`', StringComparison.Ordinal) is int tick and >= 0 ? name[..tick] : name;
}
