// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;
using Carbon.Combat.Statuses.Config;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A <c>null</c> where a gameplay document needs a value is refused with the field's name.</summary>
public sealed class NullIsNoValueTests
{
    [Fact]
    public void JsonContexts_OfTheEngine_AllRespectNullableAnnotations()
    {
        // Whatever the config loaders are built from; walked, so a new context cannot forget the option.
        List<Type> contexts = [];
        foreach (string path in Directory.GetFiles(AppContext.BaseDirectory, "Carbon.*.dll"))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (name.StartsWith("Carbon.Contracts", StringComparison.Ordinal) || name.EndsWith("Tests", StringComparison.Ordinal))
            {
                continue;
            }

            Assembly assembly = Assembly.Load(name);
            if (assembly.GetTypes().Any(static type => type.BaseType == typeof(JsonSerializerContext)))
            {
                contexts.AddRange(assembly.GetTypes().Where(static type => type.BaseType == typeof(JsonSerializerContext)));
            }
        }

        contexts.Should().HaveCountGreaterThanOrEqualTo(11);
        foreach (Type context in contexts)
        {
            PropertyInfo property = context.GetProperty("Default", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
            ((JsonSerializerContext)property.GetValue(null)!).Options.RespectNullableAnnotations.Should().BeTrue($"of {context.Name}");
        }
    }

    [Fact]
    public void SkillCatalog_ListWrittenAsNull_IsRefusedByName()
    {
        Action load = () => SkillBookCatalog.LoadFromJson("""{"version":1,"skills":null}""");

        load.Should().Throw<InvalidDataException>().WithMessage("*skills*null*");
    }

    [Fact]
    public void StatusEffects_PositionalRecordWithANull_IsRefused()
    {
        Action load = () => StatusEffectCatalog.LoadFromJson(
            """{"effects":[],"monsterProcs":[{"monster":null,"effect":"slowed","chance":0.5}]}""");

        load.Should().Throw<InvalidDataException>().WithMessage("*monster*null*$.monsterProcs[0].monster*");
    }
}
