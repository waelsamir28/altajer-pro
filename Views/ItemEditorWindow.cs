using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AlTajerPro.Models;
using AlTajerPro.Services;

namespace AlTajerPro.Views;

/// <summary>A programmatic add/edit dialog for store items.</summary>
public sealed class ItemEditorWindow : Window
{
    private readonly Item? _sourceItem;
    private readonly TextBox _nameBox = new();
    private readonly TextBox _skuBox = new();
    private readonly TextBox _barcodeBox = new();
    private readonly TextBox _unitBox = new();
    private readonly TextBox _costBox = new();
    private readonly TextBox _sellingPriceBox = new();
    private readonly TextBox _dozenPriceBox = new();
    private readonly TextBox _unitsPerDozenBox = new();
    private readonly TextBox _reorderLevelBox = new();
    private readonly TextBox _stockBox = new();
    private readonly CheckBox _quickItemBox = new();
    private readonly Border _barcodePreviewHost = new();

    /// <summary>The validated item draft after the user accepts the dialog; otherwise null.</summary>
    public Item? ResultItem { get; private set; }

    public ItemEditorWindow(Item? item = null, string? generatedBarcode = null)
    {
        _sourceItem = item;
        Title = item is null ? "إضافة صنف" : "تعديل صنف";
        Width = 640;
        Height = 770;
        MinWidth = 540;
        MinHeight = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResize;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = new FontFamily("Segoe UI");
        Background = new SolidColorBrush(Color.FromRgb(246, 248, 251));

        ConfigureInputs(item, generatedBarcode);
        Content = BuildLayout();
        UpdateBarcodePreview();
    }

    private void ConfigureInputs(Item? item, string? generatedBarcode)
    {
        ConfigureTextBox(_nameBox);
        ConfigureTextBox(_skuBox, leftToRight: true);
        ConfigureTextBox(_barcodeBox, leftToRight: true);
        ConfigureTextBox(_unitBox);
        ConfigureTextBox(_costBox, leftToRight: true);
        ConfigureTextBox(_sellingPriceBox, leftToRight: true);
        ConfigureTextBox(_dozenPriceBox, leftToRight: true);
        ConfigureTextBox(_unitsPerDozenBox, leftToRight: true);
        ConfigureTextBox(_reorderLevelBox, leftToRight: true);
        ConfigureTextBox(_stockBox, leftToRight: true);

        _nameBox.Text = item?.Name ?? string.Empty;
        _skuBox.Text = item?.Sku ?? string.Empty;
        _barcodeBox.Text = ReadOptional(item, "Barcode", string.Empty);
        if (item is null && string.IsNullOrWhiteSpace(_barcodeBox.Text))
            _barcodeBox.Text = string.IsNullOrWhiteSpace(generatedBarcode) ? BarcodeService.GenerateEan13() : generatedBarcode;
        _unitBox.Text = item?.Unit ?? "قطعة";
        _costBox.Text = FormatDecimal(item?.Cost ?? 0m);
        _sellingPriceBox.Text = FormatDecimal(item?.SellingPrice ?? 0m);
        _dozenPriceBox.Text = FormatDecimal(ReadOptional(item, "DozenPrice", 0m));
        _unitsPerDozenBox.Text = ReadOptional(item, "UnitsPerDozen", 12).ToString(CultureInfo.CurrentCulture);
        _reorderLevelBox.Text = FormatDecimal(ReadOptional(item, "ReorderLevel", 0m));
        _stockBox.Text = FormatDecimal(item?.Stock ?? 0m);
        _quickItemBox.IsChecked = ReadOptional(item, "QuickItem", false);
        _quickItemBox.Content = "إظهار كصنف سريع في شاشة البيع";
        _quickItemBox.Margin = new Thickness(0, 7, 0, 7);

        _barcodeBox.TextChanged += (_, _) => UpdateBarcodePreview();
    }

    private UIElement BuildLayout()
    {
        var root = new Grid { Margin = new Thickness(18) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var heading = new TextBlock
        {
            Text = _sourceItem is null ? "بيانات الصنف الجديد" : "تحديث بيانات الصنف",
            FontSize = 21,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(30, 55, 82)),
            Margin = new Thickness(2, 0, 2, 12)
        };
        Grid.SetRow(heading, 0);
        root.Children.Add(heading);

        var fields = new StackPanel { Margin = new Thickness(0, 0, 2, 0) };
        AddField(fields, "اسم الصنف", _nameBox);
        AddField(fields, "كود الصنف", _skuBox);
        AddBarcodeField(fields);
        AddField(fields, "الوحدة", _unitBox);
        AddField(fields, "سعر الشراء", _costBox);
        AddField(fields, "سعر بيع القطعة", _sellingPriceBox);
        AddField(fields, "سعر بيع الدزينة", _dozenPriceBox);
        AddField(fields, "عدد القطع في الدزينة", _unitsPerDozenBox);
        AddField(fields, "حد إعادة الطلب", _reorderLevelBox);
        AddField(fields, "المخزون الافتتاحي", _stockBox);
        AddField(fields, "الصنف السريع", _quickItemBox);

        var scroll = new ScrollViewer
        {
            Content = fields,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(1, 0, 5, 0)
        };
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 12, 0, 0)
        };
        var cancelButton = new Button
        {
            Content = "إلغاء",
            MinWidth = 92,
            Padding = new Thickness(15, 8, 15, 8),
            Margin = new Thickness(0, 0, 8, 0),
            IsCancel = true
        };
        cancelButton.Click += (_, _) =>
        {
            DialogResult = false;
        };
        var saveButton = new Button
        {
            Content = "حفظ",
            MinWidth = 110,
            Padding = new Thickness(16, 8, 16, 8),
            Background = new SolidColorBrush(Color.FromRgb(30, 111, 166)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            IsDefault = true
        };
        saveButton.Click += (_, _) => SaveDraft();
        buttons.Children.Add(cancelButton);
        buttons.Children.Add(saveButton);
        Grid.SetRow(buttons, 2);
        root.Children.Add(buttons);
        return root;
    }

    private void AddField(Panel parent, string label, FrameworkElement input)
    {
        var row = new Grid { Margin = new Thickness(0, 5, 0, 5) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var labelBlock = new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
            FontWeight = FontWeights.Medium,
            Foreground = new SolidColorBrush(Color.FromRgb(48, 63, 78))
        };
        Grid.SetColumn(labelBlock, 0);
        Grid.SetColumn(input, 1);
        row.Children.Add(labelBlock);
        row.Children.Add(input);
        parent.Children.Add(row);
    }

    private void AddBarcodeField(Panel parent)
    {
        var row = new Grid { Margin = new Thickness(0, 5, 0, 8) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var label = new TextBlock
        {
            Text = "الباركود",
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 9, 12, 0),
            FontWeight = FontWeights.Medium,
            Foreground = new SolidColorBrush(Color.FromRgb(48, 63, 78))
        };
        var content = new StackPanel();
        var entryRow = new Grid();
        entryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        entryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var regenerateButton = new Button
        {
            Content = "توليد جديد",
            Padding = new Thickness(10, 5, 10, 5),
            Margin = new Thickness(7, 0, 0, 0),
            ToolTip = "إنشاء باركود جديد يبدأ بالرقم 200"
        };
        regenerateButton.Click += (_, _) => _barcodeBox.Text = BarcodeService.GenerateEan13();
        Grid.SetColumn(_barcodeBox, 0);
        Grid.SetColumn(regenerateButton, 1);
        entryRow.Children.Add(_barcodeBox);
        entryRow.Children.Add(regenerateButton);
        _barcodePreviewHost.Child = new TextBlock
        {
            Text = "سيظهر معاينة الباركود هنا",
            Foreground = Brushes.Gray,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8)
        };
        _barcodePreviewHost.BorderBrush = new SolidColorBrush(Color.FromRgb(220, 226, 233));
        _barcodePreviewHost.BorderThickness = new Thickness(1);
        _barcodePreviewHost.Background = Brushes.White;
        _barcodePreviewHost.Padding = new Thickness(7);
        _barcodePreviewHost.Margin = new Thickness(0, 8, 0, 0);
        content.Children.Add(entryRow);
        content.Children.Add(_barcodePreviewHost);

        Grid.SetColumn(label, 0);
        Grid.SetColumn(content, 1);
        row.Children.Add(label);
        row.Children.Add(content);
        parent.Children.Add(row);
    }

    private void UpdateBarcodePreview()
    {
        var code = NormalizeDigits(_barcodeBox.Text.Trim());
        _barcodePreviewHost.Child = BarcodeService.IsValidEan13(code)
            ? BarcodeService.CreateBarcodeVisual(code)
            : new TextBlock
            {
                Text = "أدخل باركود EAN-13 صحيحاً لمعاينته",
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8)
            };
    }

    private void SaveDraft()
    {
        var name = _nameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            ShowValidationError("يرجى إدخال اسم الصنف.", _nameBox);
            return;
        }

        if (!TryReadDecimal(_costBox, "سعر الشراء", out var cost) ||
            !TryReadDecimal(_sellingPriceBox, "سعر بيع القطعة", out var sellingPrice) ||
            !TryReadDecimal(_dozenPriceBox, "سعر بيع الدزينة", out var dozenPrice) ||
            !TryReadDecimal(_reorderLevelBox, "حد إعادة الطلب", out var reorderLevel) ||
            !TryReadDecimal(_stockBox, "المخزون الافتتاحي", out var stock))
            return;

        if (!TryReadInt(_unitsPerDozenBox, "عدد القطع في الدزينة", out var unitsPerDozen))
            return;
        if (unitsPerDozen <= 0)
        {
            ShowValidationError("يجب أن يكون عدد القطع في الدزينة أكبر من صفر.", _unitsPerDozenBox);
            return;
        }

        var barcode = NormalizeDigits(_barcodeBox.Text.Trim());
        if (!BarcodeService.IsValidEan13(barcode))
        {
            ShowValidationError("الباركود يجب أن يتكون من 13 رقماً مع رقم تحقق صحيح.", _barcodeBox);
            return;
        }

        var draft = new Item
        {
            Id = _sourceItem?.Id ?? 0,
            Sku = string.IsNullOrWhiteSpace(_skuBox.Text) ? null : _skuBox.Text.Trim(),
            Name = name,
            Unit = string.IsNullOrWhiteSpace(_unitBox.Text) ? "قطعة" : _unitBox.Text.Trim(),
            Cost = cost,
            SellingPrice = sellingPrice,
            Stock = stock,
            IsActive = _sourceItem?.IsActive ?? true,
            CreatedAt = _sourceItem?.CreatedAt is { } createdAt && createdAt != default ? createdAt : DateTime.Now
        };
        WriteOptional(draft, "Barcode", barcode);
        WriteOptional(draft, "DozenPrice", dozenPrice);
        WriteOptional(draft, "UnitsPerDozen", unitsPerDozen);
        WriteOptional(draft, "ReorderLevel", reorderLevel);
        WriteOptional(draft, "QuickItem", _quickItemBox.IsChecked == true);

        ResultItem = draft;
        DialogResult = true;
    }

    private bool TryReadDecimal(TextBox box, string fieldName, out decimal value)
    {
        var text = NormalizeDigits(box.Text.Trim());
        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out value) ||
            decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value))
        {
            if (value >= 0)
                return true;
            ShowValidationError($"لا يمكن أن تكون قيمة «{fieldName}» سالبة.", box);
            return false;
        }
        ShowValidationError($"يرجى إدخال قيمة رقمية صحيحة في «{fieldName}». ", box);
        return false;
    }

    private bool TryReadInt(TextBox box, string fieldName, out int value)
    {
        var text = NormalizeDigits(box.Text.Trim());
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out value) ||
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            return true;
        ShowValidationError($"يرجى إدخال عدد صحيح في «{fieldName}». ", box);
        return false;
    }

    private void ShowValidationError(string message, Control control)
    {
        MessageBox.Show(this, message, "التحقق من البيانات", MessageBoxButton.OK, MessageBoxImage.Warning);
        control.Focus();
        if (control is TextBox textBox)
            textBox.SelectAll();
    }

    private static void ConfigureTextBox(TextBox box, bool leftToRight = false)
    {
        box.MinWidth = 170;
        box.Padding = new Thickness(8, 6, 8, 6);
        box.VerticalContentAlignment = VerticalAlignment.Center;
        box.Margin = new Thickness(0, 1, 0, 1);
        if (leftToRight)
        {
            box.FlowDirection = FlowDirection.LeftToRight;
            box.TextAlignment = TextAlignment.Left;
        }
    }

    private static string FormatDecimal(decimal value) => value.ToString("0.##", CultureInfo.CurrentCulture);

    private static string NormalizeDigits(string value)
    {
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] is >= '٠' and <= '٩') chars[i] = (char)('0' + chars[i] - '٠');
            else if (chars[i] is >= '۰' and <= '۹') chars[i] = (char)('0' + chars[i] - '۰');
            else if (chars[i] == '٫') chars[i] = '.';
            else if (chars[i] == '٬') chars[i] = ',';
        }
        return new string(chars);
    }

    private static T ReadOptional<T>(Item? item, string propertyName, T fallback)
    {
        var property = item?.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
        if (property is null || !property.CanRead)
            return fallback;
        var value = property.GetValue(item);
        if (value is T typed)
            return typed;
        if (value is null)
            return fallback;
        try
        {
            return (T)Convert.ChangeType(value, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T), CultureInfo.InvariantCulture);
        }
        catch (Exception) when (value is IConvertible)
        {
            return fallback;
        }
    }

    private static void WriteOptional(Item item, string propertyName, object value)
    {
        var property = item.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
        if (property is null || !property.CanWrite)
            return;

        var targetType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        var converted = targetType.IsInstanceOfType(value)
            ? value
            : Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
        property.SetValue(item, converted);
    }
}
