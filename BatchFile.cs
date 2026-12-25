using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace TTTIM.MemberSorter;

internal sealed class BatchFile
{
    internal readonly string Path;
    internal string Config, Reason;
    private string settings;
    internal SourceText Before, After;
    internal bool Changed => After != null;

    internal BatchFile(string path) => Path = path;

    internal bool Inspect(ISet<string> dirty, out SortOptions options)
    {
        options = default;
        if (dirty.Contains(Path)) { Reason = "Несохранённые правки"; return false; }
        bool enabled = Scope.Resolve(Path, out options, out Config, out settings, out Reason);
        if (Config != null && dirty.Contains(Config)) { Reason = "Настройки не сохранены"; return false; }
        if (!enabled) return false;
        if (!File.Exists(Path)) { Reason = "Нет файла на диске"; return false; }
        if ((File.GetAttributes(Path) & FileAttributes.ReadOnly) != 0)
        {
            Reason = "Только чтение";
            return false;
        }
        return true;
    }

    private bool MatchesDisk(SourceText text)
    {
        if (text.Encoding == null) return false;
        using var stream = File.OpenRead(Path);
        if (stream.Length > 4000004) return false;
        var encoding = Encoding.GetEncoding(text.Encoding.CodePage,
            EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        using var reader = new StreamReader(stream, encoding, true);
        return reader.ReadToEnd() == text.ToString();
    }

    internal void Analyze(SourceText text, SortOptions options, IEnumerable<CSharpParseOptions> projects = null)
    {
        if (text.Length > 1000000) { Reason = "Больше 1 000 000 символов"; return; }
        if (!MatchesDisk(text)) { Reason = "Текст IDE отличается от диска или неизвестна кодировка"; return; }
        string source = text.ToString();
        string sorted = projects == null ? MemberSorter.Sort(source, options, out Reason)
            : MemberSorter.SortForProjects(source, options, out Reason, projects);
        if (sorted == source)
        {
            if (string.IsNullOrEmpty(Reason)) Reason = "Без изменений";
            return;
        }
        Before = text;
        After = SourceText.From(sorted, text.Encoding, text.ChecksumAlgorithm);
        Reason = string.IsNullOrEmpty(Reason) ? "Изменится" : "Частично · " + Reason;
    }

    internal void Validate(ISet<string> dirty)
    {
        if (!Changed || dirty.Contains(Path) || dirty.Contains(Config) ||
            Scope.FindConfig(Path) != Config || File.ReadAllText(Config) != settings ||
            (File.GetAttributes(Path) & FileAttributes.ReadOnly) != 0 || !MatchesDisk(Before))
            throw new InvalidOperationException("Изменился файл или его настройки. Повторите просмотр.\n" + Path);
    }

    // Bound the line comparison for large files. The fallback shows the entire changed span.
    internal string Diff()
    {
        if (!Changed) return Reason;
        var a = Before.Lines.Select(x => x.ToString()).ToArray();
        var b = After.Lines.Select(x => x.ToString()).ToArray();
        int first = 0, endA = a.Length, endB = b.Length;
        while (first < endA && first < endB && a[first] == b[first]) first++;
        while (endA > first && endB > first && a[endA - 1] == b[endB - 1]) { endA--; endB--; }
        int n = endA - first, m = endB - first;
        var lengths = (long)(n + 1) * (m + 1) <= 2000000 ? new int[n + 1, m + 1] : null;
        if (lengths != null)
            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                    lengths[i,j] = a[first+i] == b[first+j] ? 1 + lengths[i+1,j+1]
                        : Math.Max(lengths[i+1,j], lengths[i,j+1]);
        var result = new StringBuilder();
        result.AppendLine($"@@ -{first+1},{n} +{first+1},{m} @@");
        int x = 0, y = 0;
        while (x < n || y < m)
        {
            if (x < n && y < m && a[first+x] == b[first+y])
            {
                result.AppendLine("  " + a[first+x++]);
                y++;
            }
            else if (x < n && (y == m || lengths == null || lengths[x+1,y] >= lengths[x,y+1]))
                result.AppendLine("- " + a[first+x++]);
            else result.AppendLine("+ " + b[first+y++]);
        }
        return result.ToString();
    }
}
