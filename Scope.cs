using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TTTIM.MemberSorter;

internal readonly struct SortOptions
{
    // Indices correspond to the default ranks in MemberSorter.
    private static readonly string[] Categories = {
        "fields", "constructors", "finalizers", "delegates", "events", "enums", "interfaces",
        "extensions", "properties", "indexers", "conversions", "operators", "methods", "structs", "classes"
    };
    private static readonly string[] Access = {
        "public", "internal", "protected internal", "protected", "private protected", "private"
    };
    private static readonly string[] Properties = {
        "getOnly", "init", "privateSet", "protectedSet", "internalSet", "set", "computed"
    };
    private readonly int[] categories, access, properties;
    internal int CategoryRank(int index) => categories?[index] ?? index;
    internal static string RegionName(int index)
    {
        string name = Categories[index];
        return char.ToUpperInvariant(name[0]) + name.Substring(1);
    }
    internal int AccessRank(int index) => access?[index] ?? index;
    internal int PropertyRank(int index) => properties?[index] ?? index;
    internal string[][] Orders() => new[] {
        Ordered(Categories, CategoryRank), Ordered(Access, AccessRank), Ordered(Properties, PropertyRank)
    };

    private static string[] Ordered(string[] names, Func<int,int> rank) =>
        Enumerable.Range(0, names.Length).OrderBy(rank).Select(i => names[i]).ToArray();

    internal readonly int? WithinGroup;
    internal readonly int? BetweenGroups;
    internal readonly int? BetweenMethods;
    internal readonly bool AutoRegions;

    private SortOptions(int? withinGroup, int? betweenGroups, int[] categories = null,
        int[] access = null, int[] properties = null, bool autoRegions = false, int? betweenMethods = null)
    {
        AutoRegions = autoRegions;
        this.categories = categories;
        this.access = access;
        this.properties = properties;
        WithinGroup = withinGroup;
        BetweenGroups = betweenGroups;
        BetweenMethods = betweenMethods;
    }

    internal static bool TryParse(string config, out SortOptions options) =>
        TryParse(config, out options, out _);

    internal static bool TryParse(string config, out SortOptions options, out string error)
    {
        options = default;
        error = null;
        config = config.Trim();
        if (config == "off") return false;
        if (!config.StartsWith("{", StringComparison.Ordinal))
        {
            if (TryLegacy(config, out options)) return true;
            error = "Expected on, off or a JSON object. Check spacing keys and values (0-10).";
            return false;
        }
        try
        {
            using var doc = JsonDocument.Parse(config, new JsonDocumentOptions { MaxDepth = 4 });
            bool enabled = true, autoRegions = false;
            int? within = null, between = null, methods = null;
            int[] categories = null, access = null, properties = null;
            var seen = new HashSet<string>();
            foreach (var item in doc.RootElement.EnumerateObject())
            {
                if (!seen.Add(item.Name)) throw new FormatException($"Duplicate key '{item.Name}'.");
                switch (item.Name)
                {
                    case "enabled":
                    case "autoRegions":
                        if (item.Value.ValueKind != JsonValueKind.True && item.Value.ValueKind != JsonValueKind.False)
                            throw new FormatException($"{item.Name} must be true or false.");
                        if (item.Name == "enabled") enabled = item.Value.GetBoolean();
                        else autoRegions = item.Value.GetBoolean();
                        break;
                    case "categoryOrder": categories = Ranks(item, Categories); break;
                    case "accessOrder": access = Ranks(item, Access); break;
                    case "propertyOrder": properties = Ranks(item, Properties); break;
                    case "blankLinesWithinGroup": within = Count(item); break;
                    case "blankLinesBetweenGroups": between = Count(item); break;
                    case "blankLinesBetweenMethods": methods = Count(item); break;
                    default: throw new FormatException($"Unknown key '{item.Name}'.");
                }
            }
            options = new SortOptions(within, between, categories, access, properties, autoRegions, methods);
            return enabled;
        }
        catch (Exception e) when (e is JsonException || e is FormatException || e is InvalidOperationException)
        {
            error = e.Message;
            return false;
        }
    }

    private static int Count(JsonProperty item)
    {
        if (item.Value.ValueKind == JsonValueKind.Number && item.Value.TryGetInt32(out int n) &&
            n >= 0 && n <= 10) return n;
        throw new FormatException($"{item.Name} must be an integer from 0 to 10.");
    }

    private static int[] Ranks(JsonProperty item, string[] defaults)
    {
        if (item.Value.ValueKind != JsonValueKind.Array)
            throw new FormatException($"{item.Name} must be an array.");
        var ranks = Enumerable.Repeat(-1, defaults.Length).ToArray();
        int next = 0;
        foreach (var value in item.Value.EnumerateArray())
        {
            if (value.ValueKind != JsonValueKind.String)
                throw new FormatException($"{item.Name}[{next}] must be a string.");
            string name = value.GetString();
            int index = Array.IndexOf(defaults, name);
            if (index < 0) throw new FormatException($"{item.Name}: unknown value '{name}'.");
            if (ranks[index] >= 0) throw new FormatException($"{item.Name}: duplicate '{name}'.");
            ranks[index] = next++;
        }
        for (int i = 0; i < ranks.Length; i++)
            if (ranks[i] < 0) ranks[i] = next++;
        return ranks;
    }

    private static bool TryLegacy(string config, out SortOptions options)
    {
        options = default;
        using var reader = new StringReader(config.Trim());
        if (reader.ReadLine()?.Trim() != "on") return false;
        int? within = null, between = null, methods = null;
        while (reader.ReadLine() is string line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var pair = line.Split('=');
            if (pair.Length != 2 || !int.TryParse(pair[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture,
                out int count) || count > 10) return false;
            switch (pair[0].Trim())
            {
                case "blankLinesWithinGroup" when within == null: within = count; break;
                case "blankLinesBetweenGroups" when between == null: between = count; break;
                case "blankLinesBetweenMethods" when methods == null: methods = count; break;
                default: return false;
            }
        }
        options = new SortOptions(within, between, betweenMethods: methods);
        return true;
    }
}

internal static class Scope
{
    internal static string FindConfig(string path)
    {
        for (var dir = Directory.GetParent(path); dir != null; dir = dir.Parent)
        {
            if (dir.Name.Equals("obj", StringComparison.OrdinalIgnoreCase) ||
                dir.Name.Equals("bin", StringComparison.OrdinalIgnoreCase)) return null;
            var config = Path.Combine(dir.FullName, ".tttim-sort");
            if (File.Exists(config)) return config;
        }
        return null;
    }

    internal static bool Enabled(string path) => Enabled(path, out _);

    internal static bool Enabled(string path, out SortOptions options, Action<string> report = null) =>
        Resolve(path, out options, out _, out _, out _, report);

    internal static bool Resolve(string path, out SortOptions options, out string config,
        out string content, out string reason, Action<string> report = null)
    {
        options = default;
        config = content = null;
        reason = "Неподдерживаемый путь";
        if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\") ||
            !path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) return false;
        reason = "Сгенерированный файл";
        if (new[] { ".designer.cs", ".generated.cs", ".g.cs", ".g.i.cs" }
            .Any(s => path.EndsWith(s, StringComparison.OrdinalIgnoreCase))) return false;
        config = FindConfig(path);
        reason = "Нет .tttim-sort или исключение bin/obj";
        if (config == null) return false;
        try
        {
            content = File.ReadAllText(config);
            bool enabled = SortOptions.TryParse(content, out options, out var error);
            reason = enabled ? null : error ?? "Отключено в .tttim-sort";
            if (error != null) report?.Invoke(config + ": " + error);
            return enabled;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            report?.Invoke(config + ": " + e.Message);
            reason = e.Message;
            return false;
        }
    }
}
