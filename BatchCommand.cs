using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.LanguageServices;
using Microsoft.VisualStudio.Shell;

namespace TTTIM.MemberSorter;

public sealed partial class SorterPackage
{
    protected override async Task InitializeAsync(CancellationToken cancellationToken,
        IProgress<ServiceProgressData> progress)
    {
        await base.InitializeAsync(cancellationToken, progress);
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
        var commands = (IMenuCommandService)await GetServiceAsync(typeof(IMenuCommandService));
        var id = new CommandID(new Guid("4F93E396-740E-4035-959F-E943D790282D"), 0x0100);
        commands.AddCommand(new MenuCommand(OpenBatch, id));
    }

    private void OpenBatch(object sender, EventArgs e)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        try
        {
            var components = (IComponentModel)GetService(typeof(SComponentModel));
            var workspace = components.GetService<VisualStudioWorkspace>();
            var dte = (EnvDTE.DTE)GetService(typeof(EnvDTE.DTE));
            var projects = workspace.CurrentSolution.Projects.Where(p => p.Language == LanguageNames.CSharp)
                .OrderBy(p => p.Name).ToArray();
            if (projects.Length == 0) { MessageBox.Show("Нет загруженных проектов C#.", "TTTIM Member Sorter"); return; }
            string active = dte.ActiveDocument?.ProjectItem?.ContainingProject?.FullName;
            int index = Array.FindIndex(projects, p => !string.IsNullOrEmpty(active) &&
                string.Equals(p.FilePath, active, StringComparison.OrdinalIgnoreCase));
            using var dialog = new BatchDialog(projects.Select(p => p.Name + "   " + p.FilePath).ToArray(), index + 1);
            Solution snapshot = null;
            dialog.Analyze = (selection, progress, token) => {
                ThreadHelper.ThrowIfNotOnUIThread();
                snapshot = workspace.CurrentSolution;
                var dirty = DirtyDocuments(dte);
                var projectId = selection == 0 ? null : projects[selection - 1].Id;
                return Task.Run(() => AnalyzeAsync(snapshot, projectId, dirty, progress, token), token);
            };
            dialog.Commit = async (rows, token) => {
                ThreadHelper.ThrowIfNotOnUIThread();
                var dirty = DirtyDocuments(dte);
                var updated = await Task.Run(async () => {
                    var solution = snapshot;
                    foreach (var row in rows)
                    {
                        token.ThrowIfCancellationRequested();
                        var ids = snapshot.GetDocumentIdsWithFilePath(row.Path);
                        if (ids.IsEmpty) throw new InvalidOperationException("Документ удалён из решения: " + row.Path);
                        foreach (var docId in ids)
                        {
                            var document = snapshot.GetDocument(docId);
                            if (document == null || !(await document.GetTextAsync(token).ConfigureAwait(false)).ContentEquals(row.Before))
                                throw new InvalidOperationException("Различаются связанные документы: " + row.Path);
                            solution = solution.WithDocumentText(docId, row.After);
                        }
                    }
                    foreach (var row in rows)
                    {
                        token.ThrowIfCancellationRequested();
                        row.Validate(dirty);
                    }
                    return solution;
                }, token);
                await JoinableTaskFactory.SwitchToMainThreadAsync(token);
                token.ThrowIfCancellationRequested();
                var currentDirty = DirtyDocuments(dte);
                if (workspace.CurrentSolution != snapshot || rows.Any(r =>
                    currentDirty.Contains(r.Path) || currentDirty.Contains(r.Config)))
                    throw new InvalidOperationException("Решение или документы изменились. Повторите предпросмотр.");
                if (!workspace.TryApplyChanges(updated))
                    throw new InvalidOperationException("Visual Studio отклонила изменения. Проверьте состояние файлов.");
            };
            var owner = new WindowHandle(dte.MainWindow.HWnd);
            if (dialog.ShowDialog(owner) == DialogResult.OK)
                MessageBox.Show(owner, $"Visual Studio приняла изменения. Файлов: {dialog.AppliedCount}.\n" +
                    "Проверьте открытые документы перед сохранением.", "TTTIM Member Sorter");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "TTTIM Member Sorter", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private sealed class WindowHandle : IWin32Window
    {
        internal WindowHandle(IntPtr handle) => Handle = handle;
        public IntPtr Handle { get; }
    }

    private static HashSet<string> DirtyDocuments(EnvDTE.DTE dte)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (EnvDTE.Document doc in dte.Documents)
            if (!doc.Saved && !string.IsNullOrEmpty(doc.FullName)) paths.Add(doc.FullName);
        return paths;
    }

    private static async Task<List<BatchFile>> AnalyzeAsync(Solution snapshot, ProjectId selected,
        ISet<string> dirty, IProgress<string> progress, CancellationToken token)
    {
        var docs = snapshot.Projects.Where(p => p.Language == LanguageNames.CSharp &&
            (selected == null || p.Id == selected)).SelectMany(p => p.Documents)
            .Where(d => d.FilePath != null && d.FilePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .GroupBy(d => d.FilePath, StringComparer.OrdinalIgnoreCase).ToArray();
        var rows = new List<BatchFile>();
        foreach (var group in docs)
        {
            var doc = group.First();
            token.ThrowIfCancellationRequested();
            var row = new BatchFile(doc.FilePath);
            rows.Add(row);
            if (rows.Count % 20 == 1) progress.Report($"Проверка   {rows.Count} / {docs.Length}");
            try
            {
                if (!row.Inspect(dirty, out var options)) continue;
                var source = await doc.GetTextAsync(token).ConfigureAwait(false);
                row.Analyze(source, options, group.Select(d => d.Project.ParseOptions as CSharpParseOptions));
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                row.After = null;
                row.Reason = ex.Message;
            }
        }
        return rows;
    }
}
