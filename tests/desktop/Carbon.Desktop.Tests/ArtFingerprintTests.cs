// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compilation;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class ArtFingerprintTests
{
    private static readonly Lazy<VectorArtLibrary> s_art =
        new(() => VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!));

    [Theory]
    [InlineData("rigs", "_characterRigs,_monsters,_npcs", "9AE1E795106BB2F1B0F4446B7575C6FAA989AF905F2B0DF4651F0784FB9C259D")]
    [InlineData("items", "_items,_uiIcons", "08D9842A7E20065594873052BEB4ACBA6E3136E076CCA0EADF913AF7A0791FE2")]
    [InlineData("props", "_props,_treeSapling", "59B1D92489B75626F896C98D6C0CE6006B2CB2F39F3DEBC38A7A2BEA20798287")]
    [InlineData("biomes", "_biomes", "0CAD024D545B6F67C46F56A79D5600259E695D8B5DB55CA387886CD2997A8DB6")]
    [InlineData("structures", "_structures", "2F5B09F413DEFC1708C140A577865EAF336D44B59DE4654B9AE5599F33D9BD1C")]
    [InlineData("rides", "_rides", "D06A3C650C53D86A87A5EDBD5BAD591F1C53EB82382CDEE2CBCF36B507E11168")]
    public void ShippedArt_CompilesToTheSameValues(string kind, string fields, string expected)
    {
        StringBuilder text = new();
        ArgumentNullException.ThrowIfNull(fields);
        foreach (string field in fields.Split(','))
        {
            FieldInfo info = typeof(VectorArtLibrary).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!;
            _ = text.Append(field).Append('=');
            Write(text, info.GetValue(s_art.Value));
        }

        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))).Should().Be(expected, kind);
    }

    // Every field of every compiled object, floats by their bits, dictionaries by key.
    private static void Write(StringBuilder text, object? value)
    {
        switch (value)
        {
            case null:
                _ = text.Append('~');
                return;
            case float f:
                _ = text.Append(BitConverter.SingleToInt32Bits(f)).Append(';');
                return;
            case string or bool or Enum or byte or ushort or uint or int:
                _ = text.Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append(';');
                return;
            case IDictionary map:
                _ = text.Append('{');
                foreach (object key in map.Keys.Cast<object>().OrderBy(k => Convert.ToString(k, CultureInfo.InvariantCulture), StringComparer.Ordinal))
                {
                    Write(text, key);
                    Write(text, map[key]);
                }

                _ = text.Append('}');
                return;
            case IEnumerable list:
                _ = text.Append('[');
                foreach (object? item in list)
                {
                    Write(text, item);
                }

                _ = text.Append(']');
                return;
            default:
                _ = text.Append('(').Append(value.GetType().Name).Append(':');
                for (Type? type = value.GetType(); type is not null && type != typeof(object) && type != typeof(ValueType); type = type.BaseType)
                {
                    foreach (FieldInfo field in type
                        .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                        .OrderBy(f => f.Name, StringComparer.Ordinal))
                    {
                        _ = text.Append(field.Name).Append('=');
                        Write(text, field.GetValue(value));
                    }
                }

                _ = text.Append(')');
                return;
        }
    }
}
