using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace LoadingTips.Core;

/// <summary>
/// Loads tip packs. The bundled English pack is the base; bundled packs in other languages translate text by id.
/// On top of those come the user's own packs from the packs folder: English packs add tips or replace bundled ones
/// with the same id, packs in other languages add or replace translations. The editor writes to its own pack,
/// which loads last so its changes win.
/// </summary>
public sealed class TipRepository
{
    public const string EditorPackName = "my-tips";
    private const string ResourcePrefix = "LoadingTips.Tips.";

    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // Same shape as the bundled packs: camelCase, indented, accents kept readable.
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string packsDirectory;
    private Dictionary<string, Tip> builtInTips = new();
    // language -> tip id -> text
    private readonly Dictionary<string, Dictionary<string, string>> translations = new();
    private readonly Dictionary<string, Dictionary<string, string>> builtInTranslations = new();
    private readonly HashSet<string> editorPackIds = [];
    private string? editorPackJson;

    public TipRepository(string packsDirectory) => this.packsDirectory = packsDirectory;

    public IReadOnlyList<Tip> Tips { get; private set; } = [];

    /// <summary>Folder for the user's own packs (drop-in *.json files).</summary>
    public string PacksDirectory => packsDirectory;

    /// <summary>Problems found while loading, shown in the editor. Bad files or tips are skipped, never fatal.</summary>
    public List<string> LoadMessages { get; } = [];

    public int UserPackCount { get; private set; }

    /// <summary>Languages that have any translation (bundled or user), besides English.</summary>
    public IEnumerable<string> TranslationLanguages => translations.Keys.Order();

    public void Load()
    {
        LoadMessages.Clear();
        translations.Clear();
        builtInTranslations.Clear();
        editorPackIds.Clear();
        var editorEnglishPath = EditorPackPath("en");
        editorPackJson = File.Exists(editorEnglishPath) ? File.ReadAllText(editorEnglishPath) : null;

        // Bundled packs.
        var tips = new Dictionary<string, Tip>();
        foreach (var name in Assembly.GetExecutingAssembly().GetManifestResourceNames()
                     .Where(n => n.StartsWith(ResourcePrefix) && n.EndsWith(".json")))
        {
            var pack = ReadResource(name);
            if (pack == null)
                continue;
            pack.Language ??= LanguageFromFileName(name[ResourcePrefix.Length..]);
            if (pack.Language == "en")
            {
                foreach (var tip in pack.Tips)
                {
                    tip.Source = "built-in";
                    tips.TryAdd(tip.Id, tip);
                }
            }
            else
            {
                AddTranslations(builtInTranslations, pack);
                AddTranslations(translations, pack);
            }
        }
        builtInTips = tips.ToDictionary(p => p.Key, p => p.Value.Clone());

        // User packs, the editor's own pack last so its edits win.
        UserPackCount = 0;
        var editorFiles = EditorPackFiles().ToHashSet();
        foreach (var file in UserPackFiles())
        {
            var pack = ReadFile(file);
            if (pack == null)
                continue;
            UserPackCount++;
            var fileName = Path.GetFileName(file);
            if (editorFiles.Contains(file))
                editorPackIds.UnionWith(pack.Tips.Select(t => t.Id));
            if (pack.Language == "en")
            {
                foreach (var tip in pack.Tips)
                {
                    var errors = TipValidator.Check(tip);
                    if (errors.Count > 0)
                    {
                        LoadMessages.Add($"{fileName}: skipped {(tip.Id.Length > 0 ? tip.Id : "a tip")}: {string.Join(", ", errors)}");
                        continue;
                    }
                    tip.Source = fileName;
                    tips[tip.Id] = tip;
                }
            }
            else
            {
                foreach (var entry in pack.Tips.ToList())
                {
                    var errors = TipValidator.CheckText(entry.Text, "text").ToList();
                    if (errors.Count == 0)
                        continue;
                    LoadMessages.Add($"{fileName}: skipped {(entry.Id.Length > 0 ? entry.Id : "an entry")}: {string.Join(", ", errors)}");
                    pack.Tips.Remove(entry);
                }
                AddTranslations(translations, pack);
            }
        }

        Tips = tips.Values.ToList();
        Plugin.Log.Info($"Loaded {Tips.Count} tips ({UserPackCount} user packs), translations: {string.Join(", ", translations.Keys)}");
        foreach (var message in LoadMessages)
            Plugin.Log.Warning(message);
    }

    public string TextFor(Tip tip, TipLanguage language)
    {
        var code = ResolveLanguage(language);
        return code == "en" ? tip.Text : TranslationFor(tip.Id, code) ?? tip.Text;
    }

    public string? TranslationFor(string id, string language) =>
        translations.TryGetValue(language, out var map) && map.TryGetValue(id, out var text) ? text : null;

    public Tip? BuiltInTip(string id) => builtInTips.GetValueOrDefault(id);

    public string? BuiltInTranslation(string id, string language) =>
        builtInTranslations.TryGetValue(language, out var map) && map.TryGetValue(id, out var text) ? text : null;

    public static string ResolveLanguage(TipLanguage language) => language switch
    {
        TipLanguage.Hungarian => "hu",
        TipLanguage.English => "en",
        // The game has no Hungarian client, so Auto means English for now.
        _ => "en",
    };

    /// <summary>True when the editor's pack holds this tip (an added tip or a change to a bundled one).</summary>
    public bool InEditorPack(string id) => editorPackIds.Contains(id);

    /// <summary>
    /// Saves a tip into the editor's pack, with its translations (language -> text; empty text removes it),
    /// then reloads so it shows up right away.
    /// </summary>
    public void SaveToEditorPack(Tip tip, IReadOnlyDictionary<string, string> translationTexts)
    {
        var saved = tip.Clone();
        // A bundled tip whose tags and text weren't changed (only its translation was) isn't copied into the pack,
        // so later fixes to the bundled version still reach it.
        var builtIn = BuiltInTip(saved.Id);
        var unchanged = builtIn != null && ToJson(Normalized(builtIn)) == ToJson(Normalized(saved));
        UpdatePack("en", pack =>
        {
            pack.Tips.RemoveAll(t => t.Id == saved.Id);
            if (!unchanged)
                pack.Tips.Add(saved);
        });
        foreach (var (language, text) in translationTexts)
        {
            // Don't copy a bundled translation into the user pack unchanged.
            var trimmed = text.Trim();
            var keep = trimmed.Length > 0 && trimmed != BuiltInTranslation(saved.Id, language);
            UpdatePack(language, pack =>
            {
                pack.Tips.RemoveAll(t => t.Id == saved.Id);
                if (keep)
                    pack.Tips.Add(new Tip { Id = saved.Id, Text = trimmed });
            });
        }
        Load();
    }

    /// <summary>Removes a tip and its translations from the editor's pack: a bundled tip goes back to its original.</summary>
    public void RemoveFromEditorPack(string id)
    {
        foreach (var file in EditorPackFiles())
        {
            var pack = ReadFile(file);
            if (pack == null || pack.Tips.RemoveAll(t => t.Id == id) == 0)
                continue;
            if (pack.Tips.Count == 0)
                File.Delete(file);
            else
                WritePack(file, pack);
        }
        Load();
    }

    /// <summary>A copy with tag lists in the standard order, so a reordered tag list doesn't count as a change.</summary>
    private static Tip Normalized(Tip tip)
    {
        static List<string> Order(List<string> values, string[] options) =>
            values.OrderBy(v => Array.IndexOf(options, v) is var i && i < 0 ? int.MaxValue : i).ThenBy(v => v).ToList();
        var copy = tip.Clone();
        copy.Roles = Order(copy.Roles, TipValidator.Roles);
        copy.DpsTypes = Order(copy.DpsTypes, TipValidator.DpsTypes);
        copy.Duties = Order(copy.Duties, TipValidator.Duties);
        copy.Zones = copy.Zones.Order(StringComparer.OrdinalIgnoreCase).ToList();
        return copy;
    }

    /// <summary>One tip as JSON, ready to paste into the tips array of en.json.</summary>
    public static string ToJson(Tip tip) => JsonSerializer.Serialize(tip, WriteOptions);

    /// <summary>A translation entry as JSON, ready to paste into a language pack.</summary>
    public static string TranslationJson(string id, string text) =>
        JsonSerializer.Serialize(new { id, text }, WriteOptions);

    /// <summary>The editor's English pack as JSON, or null when it doesn't exist yet.</summary>
    public string? EditorPackJson() => editorPackJson;

    /// <summary>"name.hu.json" is a Hungarian pack; a name without a language code is English.</summary>
    private static string LanguageFromFileName(string fileName)
    {
        var parts = Path.GetFileNameWithoutExtension(fileName).Split('.');
        var last = parts[^1];
        return parts.Length > 1 && last.Length is 2 or 3 && last.All(char.IsAsciiLetterLower) ? last : "en";
    }

    private IEnumerable<string> UserPackFiles()
    {
        try
        {
            Directory.CreateDirectory(packsDirectory);
            var editorFiles = EditorPackFiles().ToHashSet();
            var files = Directory.GetFiles(packsDirectory, "*.json").Order(StringComparer.OrdinalIgnoreCase).ToList();
            return files.Where(f => !editorFiles.Contains(f)).Concat(files.Where(editorFiles.Contains));
        }
        catch (Exception e)
        {
            LoadMessages.Add($"Could not read the packs folder: {e.Message}");
            return [];
        }
    }

    private IEnumerable<string> EditorPackFiles()
    {
        if (!Directory.Exists(packsDirectory))
            return [];
        return Directory.GetFiles(packsDirectory, $"{EditorPackName}*.json")
            .Where(f => Path.GetFileNameWithoutExtension(f) is var n && (n == EditorPackName || n.StartsWith(EditorPackName + ".")));
    }

    private string EditorPackPath(string language) =>
        Path.Combine(packsDirectory, language == "en" ? $"{EditorPackName}.json" : $"{EditorPackName}.{language}.json");

    private void UpdatePack(string language, Action<TipPack> change)
    {
        var path = EditorPackPath(language);
        var pack = File.Exists(path) ? ReadFile(path) : null;
        if (File.Exists(path) && pack == null)
            throw new InvalidOperationException($"{Path.GetFileName(path)} couldn't be read; fix or remove it first.");
        pack ??= new TipPack { Language = language };
        change(pack);
        // Never leave an empty pack behind, English included (saving only a translation must not create my-tips.json).
        if (pack.Tips.Count == 0)
        {
            if (File.Exists(path))
                File.Delete(path);
            return;
        }
        WritePack(path, pack);
    }

    private void WritePack(string path, TipPack pack)
    {
        Directory.CreateDirectory(packsDirectory);
        object body = pack.Language == "en"
            ? pack
            : new { pack.SchemaVersion, pack.Language, Tips = pack.Tips.Select(t => new { t.Id, t.Text }) };
        // Write to a temp file first so a crash can't leave a half-written pack.
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(body, WriteOptions) + Environment.NewLine);
        File.Move(temp, path, overwrite: true);
    }

    private static void AddTranslations(Dictionary<string, Dictionary<string, string>> target, TipPack pack)
    {
        if (!target.TryGetValue(pack.Language ?? "en", out var map))
            target[pack.Language ?? "en"] = map = new Dictionary<string, string>();
        foreach (var t in pack.Tips.Where(t => !string.IsNullOrWhiteSpace(t.Id) && t.Text.Length > 0))
            map[t.Id] = t.Text;
    }

    private TipPack? ReadResource(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if (stream == null)
            return null;
        try
        {
            return JsonSerializer.Deserialize<TipPack>(stream, ReadOptions);
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, $"Could not read bundled tip pack {name}");
            LoadMessages.Add($"Bundled pack {name} couldn't be read: {e.Message}");
            return null;
        }
    }

    private TipPack? ReadFile(string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            var pack = JsonSerializer.Deserialize<TipPack>(File.ReadAllText(path), ReadOptions);
            if (pack == null)
            {
                LoadMessages.Add($"{Path.GetFileName(path)}: empty file");
                return null;
            }
            // A translation pack without "language" must not be read as English tips with default tags.
            pack.Language ??= LanguageFromFileName(path);
            return pack;
        }
        catch (Exception e)
        {
            LoadMessages.Add($"{Path.GetFileName(path)}: {e.Message}");
            return null;
        }
    }
}
