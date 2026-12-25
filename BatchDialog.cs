using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TTTIM.MemberSorter;

internal sealed class BatchDialog : Form
{
    private readonly ComboBox scope = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 390 };
    private readonly Button scan = new Button { Text = "Предпросмотр", AutoSize = true };
    private readonly Button apply = new Button { Text = "Применить", Enabled = false, AutoSize = true };
    private readonly Button cancel = new Button { Text = "Отмена", AutoSize = true };
    private readonly Label status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ListView files = new ListView { View = View.Details, CheckBoxes = true,
        FullRowSelect = true, MultiSelect = false, HideSelection = false, Dock = DockStyle.Fill };
    private readonly TextBox details = new TextBox { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
    private readonly TextBox code = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill,
        WordWrap = false, ScrollBars = ScrollBars.Both, BackColor = SystemColors.Window,
        Font = new Font(FontFamily.GenericMonospace, 10), MaxLength = 0 };
    private readonly CancellationTokenSource stop = new CancellationTokenSource();
    private bool busy, filling;
    internal int AppliedCount { get; private set; }
    internal Func<int, IProgress<string>, CancellationToken, Task<List<BatchFile>>> Analyze;
    internal Func<BatchFile[], CancellationToken, Task> Commit;

    internal BatchDialog(string[] projects, int active)
    {
        Text = "TTTIM Member Sorter — сортировка C#";
        Size = new Size(1030, 740);
        MinimumSize = new Size(790, 520);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        CancelButton = cancel;
        cancel.DialogResult = DialogResult.None;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(9), ColumnCount = 1 };
        Controls.Add(layout);
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var all = new Button { Text = "Выбрать все", AutoSize = true };
        var none = new Button { Text = "Снять выбор", AutoSize = true };
        scope.Items.Add("Всё решение");
        scope.Items.AddRange(projects);
        scope.SelectedIndex = active;
        top.Controls.AddRange(new Control[] { new Label { Text = "Область", AutoSize = true, Anchor = AnchorStyles.Left },
            scope, scan, all, none });
        layout.Controls.Add(top, 0, 0);

        var split = new SplitContainer { Size = new Size(920, 600), Orientation = Orientation.Horizontal,
            Dock = DockStyle.Fill, SplitterDistance = 210, Panel1MinSize = 85, Panel2MinSize = 110 };
        layout.Controls.Add(split, 0, 1);
        files.Columns.Add("Файл", 210);
        files.Columns.Add("Результат", 290);
        files.Columns.Add("Путь", 470);
        split.Panel1.Controls.Add(files);
        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        split.Panel2.Controls.Add(bottom);
        bottom.Controls.Add(details, 0, 0);
        foreach (var name in new[] { "Различия  (− до, + после)", "До", "После" }) tabs.TabPages.Add(name);
        bottom.Controls.Add(tabs, 0, 1);
        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, AutoSize = true };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actions.Controls.Add(status, 0, 0);
        actions.Controls.Add(apply, 1, 0);
        actions.Controls.Add(cancel, 2, 0);
        layout.Controls.Add(actions, 0, 2);
        status.Text = "Выберите проект или всё решение и нажмите «Предпросмотр».";
        scope.SelectedIndexChanged += (_, __) => ClearResults();
        scan.Click += async (_, __) => await Run(false);
        apply.Click += async (_, __) => await Run(true);
        cancel.Click += (_, __) => Close();
        FormClosing += (_, __) => stop.Cancel();
        files.ItemCheck += (_, e) => {
            if (e.NewValue == CheckState.Checked && !((BatchFile)files.Items[e.Index].Tag).Changed)
                e.NewValue = CheckState.Unchecked;
        };
        files.ItemChecked += (_, __) => Summary();
        all.Click += (_, __) => SelectFiles(true);
        none.Click += (_, __) => SelectFiles(false);
        files.SelectedIndexChanged += (_, __) => ShowFile();
        tabs.SelectedIndexChanged += (_, __) => ShowFile();
    }

    private void SelectFiles(bool check)
    {
        if (busy) return;
        filling = true;
        foreach (ListViewItem item in files.Items) item.Checked = check && ((BatchFile)item.Tag).Changed;
        filling = false;
        Summary();
    }

    private void ShowFile()
    {
        if (tabs.SelectedTab == null) return;
        tabs.SelectedTab.Controls.Add(code);
        if (files.SelectedItems.Count == 0) { details.Clear(); code.Clear(); return; }
        var file = (BatchFile)files.SelectedItems[0].Tag;
        details.Text = file.Path + "    |    " + (file.Config ?? file.Reason);
        code.Text = !file.Changed || tabs.SelectedIndex == 0 ? file.Diff()
            : (tabs.SelectedIndex == 1 ? file.Before : file.After).ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
        code.Select(0, 0);
        code.ScrollToCaret();
    }

    private void Summary()
    {
        if (filling || busy) return;
        int selected = files.CheckedItems.Count;
        int changes = files.Items.Cast<ListViewItem>().Count(item => ((BatchFile)item.Tag).Changed);
        status.Text = $"Файлов C#   {files.Items.Count}     С изменениями   {changes}     Выбрано   {selected}";
        apply.Enabled = selected > 0;
    }

    private void ClearResults()
    {
        files.Items.Clear();
        details.Clear();
        code.Clear();
        apply.Enabled = false;
        status.Text = "Нажмите «Предпросмотр» для проверки файлов.";
    }

    private async Task Run(bool commit)
    {
        if (busy) return;
        busy = true;
        apply.Enabled = scan.Enabled = scope.Enabled = files.Enabled = false;
        try
        {
            if (commit)
            {
                var selected = files.CheckedItems.Cast<ListViewItem>().Select(x => (BatchFile)x.Tag).ToArray();
                if (selected.Length == 0) return;
                status.Text = "Повторная проверка файлов…";
                await Commit(selected, stop.Token);
                if (stop.IsCancellationRequested) return;
                AppliedCount = selected.Length;
                DialogResult = DialogResult.OK;
                Close();
                return;
            }
            ClearResults();
            status.Text = "Проверка…";
            var progress = new Progress<string>(s => { if (!IsDisposed && busy) status.Text = s; });
            var rows = await Analyze(scope.SelectedIndex, progress, stop.Token);
            if (stop.IsCancellationRequested) return;
            files.BeginUpdate();
            try
            {
                foreach (var row in rows.OrderByDescending(r => r.Changed).ThenBy(r => r.Path))
                {
                    var item = new ListViewItem(new[] { Path.GetFileName(row.Path), row.Reason, row.Path }) { Tag = row };
                    files.Items.Add(item);
                    item.Checked = row.Changed;
                }
            }
            finally { files.EndUpdate(); }
            if (files.Items.Count > 0) files.Items[0].Selected = true;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (stop.IsCancellationRequested) return;
            ClearResults();
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            busy = false;
            if (!stop.IsCancellationRequested)
            {
                scan.Enabled = scope.Enabled = files.Enabled = true;
                Summary();
            }
        }
    }
}
