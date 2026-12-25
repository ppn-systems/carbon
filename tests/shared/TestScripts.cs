// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Configuration.Modding.Scripting.Model;

namespace Carbon.Testing;

/// <summary>Builds a script runtime from documents a test writes in code.</summary>
internal static class TestScripts
{
    private static readonly JsonSerializerOptions s_options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Writes <paramref name="document"/> as the one script file of a mod and loads it as the server does.</summary>
    public static ScriptRuntime Load(string modId, ScriptDocument document)
    {
        string directory = Directory.CreateTempSubdirectory("carbon-scripts-").FullName;
        try
        {
            string path = Path.Combine(directory, "test.script.json");
            File.WriteAllText(path, JsonSerializer.Serialize(document, s_options));
            ModManifest manifest = ModManifest.LoadFromJson($$"""{"id":"{{modId}}","name":"Test","version":"1.0.0","loadOrder":1}""");
            ModPack pack = new(manifest, directory, false, null, new Dictionary<string, string>(), null, null, null, null, [path]);
            return ScriptRuntime.LoadFromMods([pack]);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
