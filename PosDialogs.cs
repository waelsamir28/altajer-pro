using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;
using AlTajerPro.Models;

namespace AlTajerPro;

public sealed class UnitSelectionWindow : Window
{
    private readonly RadioButton _piece;
    private readonly RadioButton _dozen;
    public bool SellByDozen => _dozen.IsChecked == true;

    public UnitSelectionWindow(Item item, bool defaultDozen = false)
    {
        Title = "اختيار وحدة البيع";
        Width = 390;
        Height = 250;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock { Text = item.Name, FontSize = 18, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        _piece = new RadioButton { Content = $"بيع بالقطعة — {item.SellingPrice:N2} ج.م", IsChecked = !defaultDozen, Margin = new Thickness(5), FontSize = 15 };
        _dozen = new RadioButton { Content = $"بيع بالدستة ({item.UnitsPerDozen} قطعة) — {item.DozenPrice:N2} ج.م", IsChecked = defaultDozen, Margin = new Thickness(5), FontSize = 15, IsEnabled = item.DozenPrice > 0 && item.UnitsPerDozen > 0 };
        panel.Children.Add(_piece);
        panel.Children.Add(_dozen);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 18, 0, 0) };
        var choose = new Button { Content = "اختيار", IsDefault = true, MinWidth = 95, Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(0, 0, 8, 0) };
        choose.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "إلغاء", IsCancel = true, MinWidth = 85, Padding = new Thickness(12, 7, 12, 7) };
        buttons.Children.Add(choose);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        Content = panel;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.P) { _piece.IsChecked = true; DialogResult = true; e.Handled = true; }
            if (e.Key == System.Windows.Input.Key.D && _dozen.IsEnabled) { _dozen.IsChecked = true; DialogResult = true; e.Handled = true; }
        };
    }
}

public enum OverpaymentChoice { HandCash, ApplyToPreviousBalance, KeepAsCustomerCredit }

public sealed class OverpaymentWindow : Window
{
    public OverpaymentChoice? Choice { get; private set; }

    public OverpaymentWindow(decimal extra)
    {
        Title = "معالجة المبلغ الزائد";
        Width = 500;
        Height = 300;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        var panel = new StackPanel { Margin = new Thickness(22) };
        panel.Children.Add(new TextBlock { Text = "المبلغ المدفوع أكبر من صافي الفاتورة", FontSize = 19, FontWeight = FontWeights.Bold, Foreground = Brushes.DarkOrange, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(new TextBlock { Text = $"قيمة المبلغ الزائد: {extra:N2} ج.م", FontSize = 17, Margin = new Thickness(0, 0, 0, 17) });
        AddChoice("تسليم الباقي للعميل نقداً", OverpaymentChoice.HandCash);
        AddChoice("خصم الباقي من الحساب السابق", OverpaymentChoice.ApplyToPreviousBalance);
        AddChoice("إضافة الباقي إلى رصيد العميل الدائن", OverpaymentChoice.KeepAsCustomerCredit);
        Content = panel;

        void AddChoice(string label, OverpaymentChoice choice)
        {
            var button = new Button { Content = label, HorizontalContentAlignment = HorizontalAlignment.Center, MinHeight = 38, Margin = new Thickness(0, 3, 0, 3) };
            button.Click += (_, _) => { Choice = choice; DialogResult = true; };
            panel.Children.Add(button);
        }
    }
}

public enum QuickPickerAction { None, Add, Edit, CreateNew }

public sealed class QuickItemsWindow : Window
{
    private readonly List<Item> _allItems;
    private readonly StackPanel _rows;
    private readonly TextBox _search;
    public Item? SelectedItem { get; private set; }
    public QuickPickerAction Action { get; private set; }

    public QuickItemsWindow(IEnumerable<Item> items)
    {
        _allItems = items.OrderBy(x => x.Name, StringComparer.CurrentCulture).ToList();
        Title = "الأصناف — إضافة أو تعديل";
        Width = 760;
        Height = 650;
        MinWidth = 600;
        MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        var root = new DockPanel { Margin = new Thickness(14) };
        _search = new TextBox { MinHeight = 38, Padding = new Thickness(9), Margin = new Thickness(0, 0, 0, 10), ToolTip = "بحث بالاسم أو الباركود" };
        _search.TextChanged += (_, _) => RefreshRows();
        DockPanel.SetDock(_search, Dock.Top);
        root.Children.Add(_search);
        var create = new Button { Content = "＋ إنشاء صنف جديد", MinHeight = 38, Margin = new Thickness(0, 10, 0, 0) };
        create.Click += (_, _) => { Action = QuickPickerAction.CreateNew; DialogResult = true; };
        DockPanel.SetDock(create, Dock.Bottom);
        root.Children.Add(create);
        _rows = new StackPanel();
        root.Children.Add(new ScrollViewer { Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
        RefreshRows();
    }

    private void RefreshRows()
    {
        _rows.Children.Clear();
        var query = _search.Text.Trim();
        var matching = _allItems.Where(x => query.Length == 0 || x.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) || (x.Barcode?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) || (x.Sku?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false));
        foreach (var item in matching.Take(250))
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2), Background = Brushes.White };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var detail = new TextBlock
            {
                Text = $"{item.Name}   |   قطعة {item.SellingPrice:N2} ج.م   |   دستة {item.DozenPrice:N2} ج.م   |   الرصيد {item.Stock:N2}",
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(8)
            };
            row.Children.Add(detail);
            var add = new Button { Content = "＋ إضافة", MinWidth = 83, Margin = new Thickness(3) };
            add.Click += (_, _) => { SelectedItem = item; Action = QuickPickerAction.Add; DialogResult = true; };
            Grid.SetColumn(add, 1);
            row.Children.Add(add);
            var edit = new Button { Content = "✎ تعديل", MinWidth = 83, Margin = new Thickness(3) };
            edit.Click += (_, _) => { SelectedItem = item; Action = QuickPickerAction.Edit; DialogResult = true; };
            Grid.SetColumn(edit, 2);
            row.Children.Add(edit);
            _rows.Children.Add(new Border { Child = row, BorderBrush = new SolidColorBrush(Color.FromRgb(225, 230, 235)), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(2) });
        }
    }
}

public sealed class ShortageWindow : Window
{
    public ShortageWindow(IReadOnlyList<Item> items)
    {
        Title = "كشف النواقص وحد الطلب";
        Width = 800;
        Height = 560;
        MinWidth = 620;
        MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        var root = new DockPanel { Margin = new Thickness(12) };
        var header = new DockPanel { Margin = new Thickness(4, 2, 4, 10) };
        header.Children.Add(new TextBlock { Text = $"كشف النواقص — {items.Count} صنف", FontSize = 19, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
        var print = new Button { Content = "طباعة الكشف", MinWidth = 110, Margin = new Thickness(5) };
        print.Click += (_, _) => PrintReport(items);
        DockPanel.SetDock(print, Dock.Left);
        header.Children.Add(print);
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        var grid = new DataGrid { ItemsSource = items, AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, RowHeaderWidth = 0, AlternatingRowBackground = new SolidColorBrush(Color.FromRgb(245, 248, 250)) };
        grid.Columns.Add(new DataGridTextColumn { Header = "كود الصنف", Binding = new System.Windows.Data.Binding("Sku"), Width = 120 });
        grid.Columns.Add(new DataGridTextColumn { Header = "الصنف", Binding = new System.Windows.Data.Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "الباركود", Binding = new System.Windows.Data.Binding("Barcode"), Width = 145 });
        grid.Columns.Add(new DataGridTextColumn { Header = "المخزون", Binding = new System.Windows.Data.Binding("Stock"), Width = 100 });
        grid.Columns.Add(new DataGridTextColumn { Header = "حد الطلب", Binding = new System.Windows.Data.Binding("ReorderLevel"), Width = 100 });
        root.Children.Add(grid);
        Content = root;
    }

    private void PrintReport(IReadOnlyList<Item> items)
    {
        var document = new FlowDocument { FlowDirection = FlowDirection.RightToLeft, PagePadding = new Thickness(36), FontFamily = new FontFamily("Segoe UI"), FontSize = 12 };
        document.Blocks.Add(new Paragraph(new Run("كشف النواقص وحد الطلب — التاجر برو")) { FontSize = 20, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center });
        var table = new Table();
        foreach (var _ in Enumerable.Range(0, 4)) table.Columns.Add(new TableColumn());
        var group = new TableRowGroup(); table.RowGroups.Add(group);
        var head = new TableRow(); group.Rows.Add(head);
        foreach (var text in new[] { "الصنف", "الباركود", "المخزون", "حد الطلب" }) head.Cells.Add(new TableCell(new Paragraph(new Run(text))) { FontWeight = FontWeights.Bold, Background = Brushes.LightGray });
        foreach (var item in items)
        {
            var row = new TableRow(); group.Rows.Add(row);
            foreach (var text in new[] { item.Name, item.Barcode ?? "", item.Stock.ToString("N2", CultureInfo.CurrentCulture), item.ReorderLevel.ToString("N2", CultureInfo.CurrentCulture) })
                row.Cells.Add(new TableCell(new Paragraph(new Run(text))));
        }
        document.Blocks.Add(table);
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() == true) dialog.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, "كشف النواقص");
    }
}
