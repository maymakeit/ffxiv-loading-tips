using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace LoadingTips.Core;

/// <summary>Loads the bundled tip packs. English is the base pack; other languages translate text by id.</summary>
public sealed class TipRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly Dictionary<string, Dictionary<string, string>> translations = new();

    public IReadOnlyList<Tip> Tips { get; private set; } = [];

    public void Load()
    {
        var basePack = ReadPack("en");
        Tips = basePack?.Tips ?? [];
        translations.Clear();
        foreach (var lang in new[] { "hu" })
        {
            var pack = ReadPack(lang);
            if (pack == null)
                continue;
            // TryAdd: a duplicate id in a translation must not stop the plugin from loading.
            var map = new Dictionary<string, string>();
            foreach (var t in pack.Tips.Where(t => t.Text.Length > 0))
                map.TryAdd(t.Id, t.Text);
            translations[lang] = map;
        }
        Plugin.Log.Info($"Loaded {Tips.Count} tips, translations: {string.Join(", ", translations.Keys)}");
    }

    public string TextFor(Tip tip, TipLanguage language)
    {
        var code = ResolveLanguage(language);
        if (code != "en" && translations.TryGetValue(code, out var map) && map.TryGetValue(tip.Id, out var text))
            return text;
        return tip.Text;
    }

    public static string ResolveLanguage(TipLanguage language) => language switch
    {
        TipLanguage.Hungarian => "hu",
        TipLanguage.English => "en",
        // The game has no Hungarian client, so Auto means English for now.
        _ => "en",
    };

    private static TipPack? ReadPack(string language)
    {
        var name = $"LoadingTips.Tips.{language}.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if (stream == null)
            return null;
        try
        {
            return JsonSerializer.Deserialize<TipPack>(stream, JsonOptions);
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, $"Could not read tip pack {name}");
            return null;
        }
    }
}
