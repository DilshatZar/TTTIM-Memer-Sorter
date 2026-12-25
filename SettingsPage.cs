using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.VisualStudio.Shell;

namespace TTTIM.MemberSorter;

[Guid("FA92FFB8-8755-4591-8324-7525C595EA41")]
[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[ProvideOptionPage(typeof(SettingsPage), "TTTIM Member Sorter", "Sorting", 0, 0, false)]
[ProvideMenuResource("Menus.ctmenu", 1)]
public sealed partial class SorterPackage : AsyncPackage { }

[Guid("B327713A-FDFB-4E85-A804-655E47B258E8")]
[ComVisible(true)]
public sealed class SettingsPage : DialogPage
{
    private SettingsControl control;
    private bool opened;
    private SettingsControl View => control == null || control.IsDisposed
        ? control = new SettingsControl() : control;
    protected override IWin32Window Window => View;

    private static string CurrentFile()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var dte = Package.GetGlobalService(typeof(EnvDTE.DTE)) as EnvDTE.DTE;
        var document = dte?.ActiveDocument?.FullName;
        if (string.IsNullOrEmpty(document) || !Path.IsPathRooted(document))
            document = dte?.Solution?.FullName;
        if (string.IsNullOrEmpty(document) || !Path.IsPathRooted(document)) return null;
        return Scope.FindConfig(document) ?? Path.Combine(Path.GetDirectoryName(document), ".tttim-sort");
    }

    protected override void OnActivate(CancelEventArgs e)
    {
        base.OnActivate(e);
        if (opened) return;
        string file = null;
        try { file = CurrentFile(); }
        catch (Exception ex) { System.Diagnostics.Trace.TraceError(ex.Message); }
        View.Open(file);
        opened = true;
    }

    protected override void OnApply(PageApplyEventArgs e)
    {
        try { if (opened) View.ApplyChanges(); }
        catch (Exception ex)
        {
            e.ApplyBehavior = ApplyKind.Cancel;
            MessageBox.Show(View, ex.Message, "TTTIM Member Sorter", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        opened = false;
        base.OnClosed(e);
    }

    public override void LoadSettingsFromStorage() { }
    public override void SaveSettingsToStorage() { }
}
