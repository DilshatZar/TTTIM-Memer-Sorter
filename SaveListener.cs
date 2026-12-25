using System;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.LanguageServices;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Utilities;

namespace TTTIM.MemberSorter;

[Export(typeof(IWpfTextViewCreationListener))]
[ContentType("CSharp")]
[TextViewRole(PredefinedTextViewRoles.Document)]
[PartCreationPolicy(CreationPolicy.Shared)]
[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class SaveListener : IWpfTextViewCreationListener, IVsRunningDocTableEvents3
{
    [Import(typeof(SVsServiceProvider))]
    public IServiceProvider Services { get; set; }
    [Import]
    public IVsEditorAdaptersFactoryService Adapters { get; set; }

    private IVsRunningDocumentTable table;
    private uint subscription;
    private bool sorting;

    public void TextViewCreated(IWpfTextView view)
    {
        if (subscription != 0) return;
        try
        {
            table = (IVsRunningDocumentTable)Services.GetService(typeof(SVsRunningDocumentTable));
            Marshal.ThrowExceptionForHR(table.AdviseRunningDocTableEvents(this, out subscription));
        }
        catch (Exception e) { Trace.TraceError("TTTIM registration: " + e); }
    }

    private void Report(string message)
    {
        var id = new Guid("E8A6A981-5029-47DB-B758-5BC0574A6577");
        if (Services.GetService(typeof(SVsOutputWindow)) is IVsOutputWindow output)
        {
            output.GetPane(ref id, out var pane);
            if (pane == null)
            {
                output.CreatePane(ref id, "TTTIM Member Sorter", 1, 0);
                output.GetPane(ref id, out pane);
            }
            pane?.OutputStringThreadSafe(message + Environment.NewLine);
        }
        Trace.WriteLine(message);
    }

    private CSharpParseOptions[] ProjectOptions(string path)
    {
        try
        {
            var components = Services.GetService(typeof(SComponentModel)) as IComponentModel;
            var workspace = components?.GetService<VisualStudioWorkspace>();
            if (workspace == null) return Array.Empty<CSharpParseOptions>();
            var solution = workspace.CurrentSolution;
            var ids = solution.GetDocumentIdsWithFilePath(path);
            if (ids.Length > 1)
            {
                foreach (var id in ids)
                {
                    var document = solution.GetDocument(id);
                    if (document == null || !document.TryGetText(out var text)) continue;
                    var current = workspace.GetDocumentIdInCurrentContext(text.Container);
                    if (current != null && ids.Contains(current))
                        return new[] { solution.GetProject(current.ProjectId)?.ParseOptions as CSharpParseOptions };
                }
            }
            return ids.Select(id => solution.GetProject(id.ProjectId)?.ParseOptions as CSharpParseOptions).ToArray();
        }
        catch (Exception ex)
        {
            Trace.TraceWarning("TTTIM project context: " + ex.Message);
            return Array.Empty<CSharpParseOptions>();
        }
    }

    public int OnBeforeSave(uint cookie)
    {
        if (sorting) return 0;
        IntPtr data = IntPtr.Zero;
        try
        {
            sorting = true;
            if (table.GetDocumentInfo(cookie, out _, out _, out _, out var path,
                out _, out _, out data) < 0 || data == IntPtr.Zero ||
                !Scope.Enabled(path, out var options, Report)) return 0;
            if (!(Marshal.GetObjectForIUnknown(data) is IVsTextLines lines)) return 0;
            var buffer = Adapters.GetDocumentBuffer(lines);
            if (buffer == null || !buffer.ContentType.IsOfType("CSharp") || !buffer.CheckEditAccess())
                return 0;
            var snapshot = buffer.CurrentSnapshot;
            var source = snapshot.GetText();
            var sorted = MemberSorter.SortForProjects(source, options, out var reason, ProjectOptions(path));
            if ((source == sorted && source.IndexOf("#region", StringComparison.Ordinal) >= 0) ||
                (!string.IsNullOrEmpty(reason) && source.IndexOf("#if", StringComparison.Ordinal) >= 0))
                Report(path + ": " + (string.IsNullOrEmpty(reason)
                    ? "Нет перестановок внутри участков. При равном приоритете порядок сохраняется."
                    : reason));
            if (source == sorted || snapshot != buffer.CurrentSnapshot) return 0;

            using var edit = buffer.CreateEdit(EditOptions.DefaultMinimalChange, null, this);
            if (edit.Replace(0, snapshot.Length, sorted) && !edit.HasFailedChanges) edit.Apply();
            else edit.Cancel();
        }
        catch (Exception e) { Trace.TraceError("TTTIM sort: " + e); }
        finally
        {
            sorting = false;
            if (data != IntPtr.Zero) Marshal.Release(data);
        }
        return 0;
    }

    public int OnAfterFirstDocumentLock(uint a, uint b, uint c, uint d) => 0;
    public int OnBeforeLastDocumentUnlock(uint a, uint b, uint c, uint d) => 0;
    public int OnAfterSave(uint a) => 0;
    public int OnAfterAttributeChange(uint a, uint b) => 0;
    public int OnBeforeDocumentWindowShow(uint a, int b, IVsWindowFrame c) => 0;
    public int OnAfterDocumentWindowHide(uint a, IVsWindowFrame b) => 0;
    public int OnAfterAttributeChangeEx(uint a, uint b, IVsHierarchy c, uint d, string e,
        IVsHierarchy f, uint g, string h) => 0;
}
