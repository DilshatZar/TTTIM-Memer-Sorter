using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace TTTIM.MemberSorter;

internal sealed class SettingsControl : UserControl
{
    private readonly TextBox path = new TextBox { ReadOnly = true, Dock = DockStyle.Fill,
        BackColor = SystemColors.Window, AccessibleName = "Файл настроек" };
    private readonly CheckBox enabled = new CheckBox { Text = "Сортировать при сохранении", AutoSize = true };
    private readonly CheckBox regions = new CheckBox { Text = "Создавать #region", AutoSize = true };
    private readonly ComboBox within = Selector("Внутри группы"), between = Selector("Между группами");
    private readonly ComboBox methods = Selector("Между методами");
    private readonly ComboBox group = Selector("Правила сортировки");
    private readonly ListBox order = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, AccessibleName = "Порядок" };
    private readonly Button up = ActionButton("↑ Вверх"), down = ActionButton("↓ Вниз");
    private readonly TextBox preview = new TextBox {
        Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false,
        Dock = DockStyle.Fill, BackColor = SystemColors.Window, AccessibleName = "Предпросмотр"
    };
    private readonly Label status = new Label { AutoSize = true, Dock = DockStyle.Fill };
    private readonly TableLayoutPanel editor = Grid();
    private SettingsDraft draft;
    private bool loading;

    private static ComboBox Selector(string name) => new ComboBox {
        AccessibleName = name, DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill
    };
    private static Button ActionButton(string text) => new Button { AutoSize = true, Text = text };
    private static TableLayoutPanel Grid() => new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        row.Controls.AddRange(controls);
        return row;
    }

    internal SettingsControl()
    {
        AutoScroll = true;
        AutoScaleMode = AutoScaleMode.Font;
        var layout = Grid();
        layout.MinimumSize = new Size(440, 335);
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var browse = ActionButton("Папка…");
        var target = Grid();
        target.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        target.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        target.AutoSize = true;
        target.Controls.Add(new Label { Text = "Файл настроек", Anchor = AnchorStyles.Left, AutoSize = true }, 0, 0);
        target.Controls.Add(path, 1, 0);
        layout.Controls.Add(target, 0, 0);
        layout.Controls.Add(browse, 1, 0);
        layout.Controls.Add(editor, 0, 1);
        layout.SetColumnSpan(editor, 2);
        layout.Controls.Add(status, 0, 2);
        layout.SetColumnSpan(status, 2);
        Controls.Add(layout);

        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        for (int i = 0; i < 7; i++)
            editor.RowStyles.Add(i == 4 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        var flags = Row(enabled, regions);
        editor.Controls.Add(flags, 0, 0);
        editor.SetColumnSpan(flags, 2);
        var spacing = new TableLayoutPanel { ColumnCount = 3, Dock = DockStyle.Fill, AutoSize = true };
        editor.Controls.Add(spacing, 0, 1);
        editor.SetColumnSpan(spacing, 2);
        foreach (var box in new[] { within, between, methods })
        {
            box.Items.Add(box == methods ? "Как внутри группы" : "Как в файле");
            for (int i = 0; i <= 10; i++) box.Items.Add(i);
            int column = spacing.ColumnStyles.Count;
            spacing.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            spacing.Controls.Add(new Label { Text = box.AccessibleName + " (пустых строк)", AutoSize = true }, column, 0);
            spacing.Controls.Add(box, column, 1);
            box.SelectedIndexChanged += UpdatePreview;
        }
        group.Items.AddRange(new[] { "Категории", "Уровни доступа", "Виды свойств" });
        group.SelectedIndex = 0;
        editor.Controls.Add(group, 0, 3);
        editor.Controls.Add(new Label { Text = "Предпросмотр", AutoSize = true }, 1, 3);
        editor.Controls.Add(order, 0, 4);
        editor.Controls.Add(Row(up, down), 0, 5);
        var reset = ActionButton("Сбросить правила");
        editor.Controls.Add(reset, 0, 6);
        preview.Font = new Font(FontFamily.GenericMonospace, 9);
        editor.Controls.Add(preview, 1, 4);
        editor.SetRowSpan(preview, 3);
        enabled.CheckedChanged += UpdatePreview;
        regions.CheckedChanged += UpdatePreview;
        group.SelectedIndexChanged += (_, __) => ShowOrder(0);
        order.SelectedIndexChanged += (_, __) => {
            up.Enabled = order.SelectedIndex > 0;
            down.Enabled = order.SelectedIndex >= 0 && order.SelectedIndex < order.Items.Count - 1;
        };
        up.Click += (_, __) => MoveItem(-1);
        down.Click += (_, __) => MoveItem(1);
        reset.Click += (_, __) => { draft.Reset(); Populate(); };
        browse.Click += (_, __) => Browse();
        editor.Enabled = false;
    }

    private void Browse()
    {
        using var picker = new FolderBrowserDialog { Description = "Папка для .tttim-sort", ShowNewFolderButton = false };
        if (draft != null) picker.SelectedPath = Path.GetDirectoryName(draft.FileName);
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        if (draft?.Changed == true && MessageBox.Show(this, "Отменить несохранённые изменения правил?",
            "TTTIM Member Sorter", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        Open(Path.Combine(picker.SelectedPath, ".tttim-sort"));
    }

    internal void Open(string file)
    {
        draft = null;
        editor.Enabled = false;
        path.Text = file ?? "";
        path.SelectionStart = path.TextLength;
        path.ScrollToCaret();
        order.Items.Clear();
        preview.Clear();
        if (file == null) { status.Text = "Выберите папку с настройками."; return; }
        try
        {
            draft = new SettingsDraft(file);
            Populate();
            editor.Enabled = true;
        }
        catch (Exception ex)
        {
            draft = null;
            status.Text = "Не удалось открыть настройки. " + ex.Message;
        }
    }

    private void Populate()
    {
        loading = true;
        enabled.Checked = draft.Enabled;
        regions.Checked = draft.AutoRegions;
        within.SelectedIndex = (draft.Within ?? -1) + 1;
        between.SelectedIndex = (draft.Between ?? -1) + 1;
        methods.SelectedIndex = (draft.Methods ?? -1) + 1;
        ShowOrder(0);
        loading = false;
        UpdatePreview(this, EventArgs.Empty);
    }

    private void ShowOrder(int index)
    {
        order.Items.Clear();
        order.Items.AddRange(draft.Orders[group.SelectedIndex]);
        order.SelectedIndex = index;
    }

    private void MoveItem(int offset)
    {
        int index = order.SelectedIndex;
        draft.Move(group.SelectedIndex, index, offset);
        ShowOrder(index + offset);
        UpdatePreview(this, EventArgs.Empty);
    }

    private void UpdatePreview(object sender, EventArgs e)
    {
        if (loading || draft == null) return;
        draft.Enabled = enabled.Checked;
        draft.AutoRegions = regions.Checked;
        draft.Within = within.SelectedIndex > 0 ? within.SelectedIndex - 1 : null;
        draft.Between = between.SelectedIndex > 0 ? between.SelectedIndex - 1 : null;
        draft.Methods = methods.SelectedIndex > 0 ? methods.SelectedIndex - 1 : null;
        preview.Text = draft.Preview().Replace("\r\n", "\n").Replace("\n", "\r\n");
        status.Text = draft.Changed ? "При подтверждении правила будут записаны в .tttim-sort в формате JSON."
            : File.Exists(draft.FileName) ? "Правила действуют для папки и её подпапок." : "Файл ещё не создан. Включите сортировку.";
    }

    internal void ApplyChanges()
    {
        draft?.Save();
        if (draft != null) UpdatePreview(this, EventArgs.Empty);
    }
}
