using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace TTTIM.MemberSorter;

internal sealed class SettingsDraft
{
    private static readonly JsonSerializerOptions Format = new JsonSerializerOptions { WriteIndented = true };
    internal readonly string FileName;
    private string original;
    private string initial;
    internal bool Enabled, AutoRegions;
    internal int? Within, Between, Methods;
    internal string[][] Orders;

    internal SettingsDraft(string path)
    {
        FileName = path;
        original = Read();
        Enabled = SortOptions.TryParse(original ?? "off", out var options, out var error);
        if (error != null) throw new FormatException(error);
        SetRules(options);
        initial = Json();
    }

    private string Read() => File.Exists(FileName) ? File.ReadAllText(FileName) : null;

    private void SetRules(SortOptions options)
    {
        AutoRegions = options.AutoRegions;
        Within = options.WithinGroup;
        Between = options.BetweenGroups;
        Methods = options.BetweenMethods;
        Orders = options.Orders();
    }

    internal void Reset() => SetRules(default);

    internal void Move(int group, int index, int delta)
    {
        var list = Orders[group];
        int next = index + delta;
        (list[index], list[next]) = (list[next], list[index]);
    }

    private string Json()
    {
        var values = new Dictionary<string, object> {
            ["enabled"] = Enabled, ["autoRegions"] = AutoRegions,
            ["categoryOrder"] = Orders[0], ["accessOrder"] = Orders[1], ["propertyOrder"] = Orders[2]
        };
        if (Within.HasValue) values["blankLinesWithinGroup"] = Within.Value;
        if (Between.HasValue) values["blankLinesBetweenGroups"] = Between.Value;
        if (Methods.HasValue) values["blankLinesBetweenMethods"] = Methods.Value;
        return JsonSerializer.Serialize(values, Format) + Environment.NewLine;
    }

    internal bool Changed => initial != Json();

    internal string Preview()
    {
        const string sample = @"class Counter
{
    private void Add() { count++; }
    public int Total => count;
    public int Limit { get; set; }
    private int count;
    public Counter() { }
    public int Step { get; init; }
    public void Reset() { count = 0; }
}";
        if (!Enabled) return sample;
        if (!SortOptions.TryParse(Json(), out var rules, out var error)) throw new FormatException(error);
        return MemberSorter.Sort(sample, rules);
    }

    internal void Save()
    {
        string json = Json();
        if (json == initial) return;
        SortOptions.TryParse(json, out _, out var error);
        if (error != null) throw new FormatException(error);
        if (original != Read()) throw new IOException("Файл изменён извне. Откройте настройки заново.");
        string temp = FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, json);
            if (original == null) File.Move(temp, FileName);
            else File.Replace(temp, FileName, null);
            initial = original = json;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
