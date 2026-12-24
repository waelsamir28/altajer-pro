using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using AlTajerPro.Services;

namespace AlTajerPro;

/// <summary>Programmatic Arabic RTL settings editor. Changes are previews until SaveSettings is invoked.</summary>
public sealed class SettingsWindow : Window
{
    private readonly SettingsService _settingsService;
    private readonly ProgramSettings _originalSettings;
    private readonly List<Action> _refreshers = new();
    private bool _suppressEvents;
    private Image? _logoPreview;
    private Border? _appearancePreview;
    private TextBlock? _appearancePreviewText;
    private Border? _invoicePreview;
    private TextBlock? _invoicePreviewText;
    private TextBlock? _fontSizeValue;

    public SettingsWindow(SettingsService settingsService, ProgramSettings currentSettings)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        ArgumentNullException.ThrowIfNull(currentSettings);
        CurrentSettings = Normalize(SettingsService.Copy(currentSettings));
        _originalSettings = SettingsService.Copy(CurrentSettings);

        Title = "إعدادات التاجر برو";
        Width = 1060;
        Height = 760;
        MinWidth = 850;
        MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = new FontFamily("Cairo");
        FontSize = 14;
        Background = new SolidColorBrush(Color.FromRgb(244, 246, 248));

        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = "بيانات المتجر", Content = BuildStoreTab() });
        tabs.Items.Add(new TabItem { Header = "المظهر ونقطة البيع", Content = BuildAppearanceTab() });
        tabs.Items.Add(new TabItem { Header = "الفواتير", Content = BuildInvoiceTab() });
        tabs.Items.Add(new TabItem { Header = "النسخ الاحتياطي", Content = BuildBackupTab() });
        root.Children.Add(tabs);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 12, 0, 0)
        };
        var saveButton = MakeButton("حفظ الإعدادات", true);
        saveButton.Click += (_, _) =>
        {
            if (SaveSettings())
                Close();
        };
        var defaultsButton = MakeButton("استعادة الافتراضي", false);
        defaultsButton.Click += (_, _) => RestoreDefaults();
        var cancelButton = MakeButton("إغلاق دون حفظ", false);
        cancelButton.Click += (_, _) =>
        {
            PreviewChanged?.Invoke(SettingsService.Copy(_originalSettings));
            Close();
        };
        buttons.Children.Add(saveButton);
        buttons.Children.Add(defaultsButton);
        buttons.Children.Add(cancelButton);
        Grid.SetRow(buttons, 1);
        root.Children.Add(buttons);
        Content = root;

        RefreshControls();
        RefreshPreviews();
    }

    /// <summary>Raised with a detached settings snapshot immediately after a previewable value changes.</summary>
    public event Action<ProgramSettings>? PreviewChanged;

    /// <summary>The settings being edited; they are not persisted until SaveSettings is called.</summary>
    public ProgramSettings CurrentSettings { get; private set; }

    /// <summary>Indicates that this window successfully saved its current settings.</summary>
    public bool WasSaved { get; private set; }

    /// <summary>Persists the current settings to %LOCALAPPDATA%\AlTajerPro\settings.json.</summary>
    public bool SaveSettings()
    {
        try
        {
            _settingsService.SaveSettings(CurrentSettings);
            WasSaved = true;
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"تعذر حفظ الإعدادات: {ex.Message}", "إعدادات التاجر برو", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    /// <summary>Replaces the editable values with built-in defaults without writing to disk.</summary>
    public void RestoreDefaults()
    {
        CurrentSettings = Normalize(_settingsService.CreateDefaultSettings());
        RefreshControls();
        RefreshPreviews();
        RaisePreviewChanged();
    }

    private UIElement BuildStoreTab()
    {
        var content = NewTabContent();
        content.Children.Add(Heading("بيانات المتجر التي تظهر في النظام والفواتير"));
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 12) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < 4; i++)
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        AddGridField(grid, 0, 0, "اسم المتجر", () => CurrentSettings.StoreName, value => CurrentSettings.StoreName = value);
        AddGridField(grid, 0, 1, "اسم المدير", () => CurrentSettings.ManagerName, value => CurrentSettings.ManagerName = value);
        AddGridField(grid, 1, 0, "رقم الهاتف", () => CurrentSettings.Phone, value => CurrentSettings.Phone = value);
        AddGridField(grid, 1, 1, "العنوان", () => CurrentSettings.Address, value => CurrentSettings.Address = value);
        AddGridField(grid, 2, 0, "الرقم الضريبي", () => CurrentSettings.TaxId, value => CurrentSettings.TaxId = value);
        AddGridField(grid, 2, 1, "السجل التجاري", () => CurrentSettings.CommercialRegister, value => CurrentSettings.CommercialRegister = value);
        Grid.SetRowSpan(grid, 1);
        content.Children.Add(grid);

        content.Children.Add(Heading("شعار المتجر"));
        var logoPanel = new DockPanel { Margin = new Thickness(0, 3, 0, 8), LastChildFill = true };
        var logoButton = MakeButton("اختيار صورة…", false);
        logoButton.Margin = new Thickness(0, 0, 0, 0);
        logoButton.Click += (_, _) => PickLogo();
        DockPanel.SetDock(logoButton, Dock.Right);
        logoPanel.Children.Add(logoButton);
        var pathBox = new TextBox
        {
            IsReadOnly = true,
            Padding = new Thickness(8),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        pathBox.Text = CurrentSettings.LogoPath;
        logoPanel.Children.Add(pathBox);
        _refreshers.Add(() => pathBox.Text = CurrentSettings.LogoPath);
        content.Children.Add(logoPanel);
        _logoPreview = new Image { Width = 150, Height = 90, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Right };
        content.Children.Add(new Border
        {
            Child = _logoPreview,
            Width = 170,
            Height = 106,
            Padding = new Thickness(8),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(220, 225, 230)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6)
        });
        UpdateLogoPreview();
        return WrapScrollable(content);
    }

    private UIElement BuildAppearanceTab()
    {
        var content = NewTabContent();
        content.Children.Add(Heading("المظهر العام"));
        var general = new Grid { Margin = new Thickness(0, 4, 0, 10) };
        general.ColumnDefinitions.Add(new ColumnDefinition());
        general.ColumnDefinitions.Add(new ColumnDefinition());
        general.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        general.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddGridControl(general, 0, 0, "السمة", CreateEnumCombo(
            new[] { (AppTheme.Default, "Default"), (AppTheme.MidnightBlue, "Midnight Blue"), (AppTheme.CleanLight, "Clean Light"), (AppTheme.EmeraldDark, "Emerald Dark"), (AppTheme.SlateModern, "Slate Modern") },
            () => CurrentSettings.Theme, value => CurrentSettings.Theme = value));
        AddGridControl(general, 0, 1, "الخط العربي", CreateEnumCombo(
            new[] { (ArabicFontOption.Cairo, "Cairo"), (ArabicFontOption.Tajawal, "Tajawal"), (ArabicFontOption.Almarai, "Almarai"), (ArabicFontOption.IBM_Plex_Sans_Arabic, "IBM Plex Sans Arabic"), (ArabicFontOption.Changa, "Changa"), (ArabicFontOption.Amiri, "Amiri") },
            () => CurrentSettings.ArabicFont, value => CurrentSettings.ArabicFont = value));

        var sizePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var sizeSlider = new Slider { Minimum = 12, Maximum = 20, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 230, VerticalAlignment = VerticalAlignment.Center };
        sizeSlider.Value = CurrentSettings.GlobalFontSize;
        _fontSizeValue = new TextBlock { Width = 40, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        sizeSlider.ValueChanged += (_, _) =>
        {
            if (_suppressEvents) return;
            CurrentSettings.GlobalFontSize = sizeSlider.Value;
            _fontSizeValue.Text = sizeSlider.Value.ToString("0");
            Changed();
        };
        _refreshers.Add(() => sizeSlider.Value = Math.Clamp(CurrentSettings.GlobalFontSize, 12, 20));
        sizePanel.Children.Add(sizeSlider);
        sizePanel.Children.Add(_fontSizeValue);
        AddGridControl(general, 1, 0, "حجم الخط (12–20)", sizePanel);
        AddGridControl(general, 1, 1, "وزن الخط", CreateEnumCombo(
            new[] { (SettingsFontWeight.Light, "Light"), (SettingsFontWeight.Medium, "Medium"), (SettingsFontWeight.Bold, "Bold") },
            () => CurrentSettings.GlobalFontWeight, value => CurrentSettings.GlobalFontWeight = value));
        content.Children.Add(general);

        _appearancePreviewText = new TextBlock
        {
            Text = "معاينة الخط العربي — إجمالي الفاتورة: ١٬٢٥٠٫٠٠ ج.م\nتم تطبيق الخط والحجم والوزن المختارة على هذه المعاينة.",
            TextWrapping = TextWrapping.Wrap,
            FontSize = CurrentSettings.GlobalFontSize,
            Padding = new Thickness(14)
        };
        _appearancePreview = new Border
        {
            Child = _appearancePreviewText,
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2),
            Margin = new Thickness(0, 2, 0, 12)
        };
        content.Children.Add(_appearancePreview);

        content.Children.Add(Heading("ألوان مبالغ نقطة البيع — أدخل رمز اللون بصيغة #AARRGGBB أو #RRGGBB"));
        AddColorField(content, "الإجمالي", () => CurrentSettings.PosGrossAmountColor, value => CurrentSettings.PosGrossAmountColor = value);
        AddColorField(content, "الصافي", () => CurrentSettings.PosNetAmountColor, value => CurrentSettings.PosNetAmountColor = value);
        AddColorField(content, "المدفوع", () => CurrentSettings.PosPaidAmountColor, value => CurrentSettings.PosPaidAmountColor = value);
        AddColorField(content, "المتبقي", () => CurrentSettings.PosRemainingAmountColor, value => CurrentSettings.PosRemainingAmountColor = value);
        AddColorField(content, "الرصيد السابق", () => CurrentSettings.PosPreviousBalanceColor, value => CurrentSettings.PosPreviousBalanceColor = value);
        content.Children.Add(Heading("ألوان خلفية مبالغ نقطة البيع"));
        AddColorField(content, "خلفية الإجمالي", () => CurrentSettings.PosGrossAmountBackground, value => CurrentSettings.PosGrossAmountBackground = value);
        AddColorField(content, "خلفية الصافي", () => CurrentSettings.PosNetAmountBackground, value => CurrentSettings.PosNetAmountBackground = value);
        AddColorField(content, "خلفية المدفوع", () => CurrentSettings.PosPaidAmountBackground, value => CurrentSettings.PosPaidAmountBackground = value);
        AddColorField(content, "خلفية المتبقي", () => CurrentSettings.PosRemainingAmountBackground, value => CurrentSettings.PosRemainingAmountBackground = value);
        AddColorField(content, "خلفية الرصيد السابق", () => CurrentSettings.PosPreviousBalanceBackground, value => CurrentSettings.PosPreviousBalanceBackground = value);

        content.Children.Add(Heading("عناصر نقطة البيع الظاهرة"));
        var toggles = new UniformGrid { Columns = 3, Margin = new Thickness(0, 4, 0, 10) };
        AddCheck(toggles, "صورة المنتج", () => CurrentSettings.ShowProductImage, value => CurrentSettings.ShowProductImage = value);
        AddCheck(toggles, "رمز المنتج", () => CurrentSettings.ShowSku, value => CurrentSettings.ShowSku = value);
        AddCheck(toggles, "الباركود", () => CurrentSettings.ShowBarcode, value => CurrentSettings.ShowBarcode = value);
        AddCheck(toggles, "المخزون", () => CurrentSettings.ShowStock, value => CurrentSettings.ShowStock = value);
        AddCheck(toggles, "رصيد العميل", () => CurrentSettings.ShowCustomerBalance, value => CurrentSettings.ShowCustomerBalance = value);
        AddCheck(toggles, "الرصيد السابق", () => CurrentSettings.ShowPreviousBalance, value => CurrentSettings.ShowPreviousBalance = value);
        AddCheck(toggles, "شبكة الأصناف السريعة", () => CurrentSettings.ShowQuickItems, value => CurrentSettings.ShowQuickItems = value);
        AddCheck(toggles, "الخصم", () => CurrentSettings.ShowDiscount, value => CurrentSettings.ShowDiscount = value);
        AddCheck(toggles, "ملاحظات الفاتورة", () => CurrentSettings.ShowInvoiceNotes, value => CurrentSettings.ShowInvoiceNotes = value);
        content.Children.Add(toggles);
        return WrapScrollable(content);
    }

    private UIElement BuildInvoiceTab()
    {
        var content = NewTabContent();
        content.Children.Add(Heading("قالب الفاتورة ومعلوماتها"));
        var templateCombo = CreateEnumCombo(
            new[] { (InvoiceTemplateOption.Mm80, "80mm"), (InvoiceTemplateOption.A5, "A5"), (InvoiceTemplateOption.A4, "A4"), (InvoiceTemplateOption.Modern, "Modern"), (InvoiceTemplateOption.Classic, "Classic") },
            () => CurrentSettings.InvoiceTemplate, value => CurrentSettings.InvoiceTemplate = value);
        content.Children.Add(Labeled("قالب الفاتورة", templateCombo));
        AddColorField(content, "اللون الأساسي", () => CurrentSettings.InvoicePrimaryColor, value => CurrentSettings.InvoicePrimaryColor = value);
        AddColorField(content, "لون النص", () => CurrentSettings.InvoiceTextColor, value => CurrentSettings.InvoiceTextColor = value);
        AddColorField(content, "لون الخلفية", () => CurrentSettings.InvoiceBackgroundColor, value => CurrentSettings.InvoiceBackgroundColor = value);

        var visibility = new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 8) };
        AddCheck(visibility, "إظهار شعار المتجر", () => CurrentSettings.ShowInvoiceLogo, value => CurrentSettings.ShowInvoiceLogo = value);
        AddCheck(visibility, "إظهار الرقم الضريبي", () => CurrentSettings.ShowInvoiceTaxId, value => CurrentSettings.ShowInvoiceTaxId = value);
        AddCheck(visibility, "إظهار السجل التجاري", () => CurrentSettings.ShowInvoiceCommercialRegister, value => CurrentSettings.ShowInvoiceCommercialRegister = value);
        AddCheck(visibility, "إظهار التذييل", () => CurrentSettings.ShowInvoiceFooter, value => CurrentSettings.ShowInvoiceFooter = value);
        content.Children.Add(visibility);
        content.Children.Add(Labeled("نص تذييل مخصص", CreateTextBox(CurrentSettings.CustomInvoiceFooter, value => CurrentSettings.CustomInvoiceFooter = value, true, () => CurrentSettings.CustomInvoiceFooter)));

        content.Children.Add(Heading("معاينة الفاتورة"));
        _invoicePreviewText = new TextBlock
        {
            Text = "فاتورة مبيعات\nاسم المتجر — ١٢٣٤٥٦\nالإجمالي: ١٬٢٥٠٫٠٠ ج.م\nشكراً لتعاملكم معنا",
            TextWrapping = TextWrapping.Wrap,
            Padding = new Thickness(16),
            FontSize = CurrentSettings.GlobalFontSize
        };
        _invoicePreview = new Border
        {
            Child = _invoicePreviewText,
            Padding = new Thickness(3),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(6),
            MaxWidth = 600,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        content.Children.Add(_invoicePreview);
        return WrapScrollable(content);
    }

    private UIElement BuildBackupTab()
    {
        var content = NewTabContent();
        content.Children.Add(Heading("مكان حفظ النسخ الاحتياطية"));
        content.Children.Add(new TextBlock
        {
            Text = "اختر المجلد الذي سيستخدمه النظام لحفظ النسخ الاحتياطية. يمكن كتابة المسار مباشرة أو استخدام زر اختيار المجلد.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 2, 0, 12)
        });
        var row = new DockPanel { LastChildFill = true };
        var browse = MakeButton("اختيار مجلد…", false);
        browse.Click += (_, _) => PickBackupFolder();
        DockPanel.SetDock(browse, Dock.Right);
        row.Children.Add(browse);
        var folderBox = CreateTextBox(CurrentSettings.BackupFolder, value => CurrentSettings.BackupFolder = value, true, () => CurrentSettings.BackupFolder);
        folderBox.FlowDirection = FlowDirection.LeftToRight;
        folderBox.TextAlignment = TextAlignment.Left;
        folderBox.Margin = new Thickness(0, 0, 8, 0);
        row.Children.Add(folderBox);
        content.Children.Add(row);
        content.Children.Add(new TextBlock
        {
            Text = $"المسار الافتراضي: {Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AlTajerPro", "Backups")}",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.Gray,
            Margin = new Thickness(0, 10, 0, 0)
        });
        return WrapScrollable(content);
    }

    private void AddGridField(Grid grid, int row, int column, string label, Func<string> getter, Action<string> setter)
    {
        AddGridControl(grid, row, column, label, CreateTextBox(getter(), setter, true, getter));
    }

    private void AddGridControl(Grid grid, int row, int column, string label, UIElement control)
    {
        var panel = new StackPanel { Margin = new Thickness(5, 3, 5, 5) };
        panel.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(control);
        Grid.SetRow(panel, row);
        Grid.SetColumn(panel, column);
        grid.Children.Add(panel);
    }

    private UIElement Labeled(string label, UIElement control)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 3, 0, 8) };
        panel.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(control);
        return panel;
    }

    private TextBox CreateTextBox(string initialValue, Action<string> setter, bool preview, Func<string>? getter = null)
    {
        var box = new TextBox
        {
            Text = initialValue ?? string.Empty,
            MinHeight = 34,
            Padding = new Thickness(8, 5, 8, 5),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        box.TextChanged += (_, _) =>
        {
            if (_suppressEvents) return;
            setter(box.Text);
            Changed(preview);
        };
        if (getter is not null)
        {
            _refreshers.Add(() => box.Text = getter());
        }
        return box;
    }

    private ComboBox CreateEnumCombo<T>(IReadOnlyList<(T Value, string Label)> options, Func<T> getter, Action<T> setter) where T : struct, Enum
    {
        var combo = new ComboBox { MinHeight = 34, Padding = new Thickness(5), ItemsSource = options.Select(option => option.Label).ToArray() };
        combo.SelectedItem = options.FirstOrDefault(option => EqualityComparer<T>.Default.Equals(option.Value, getter())).Label;
        combo.SelectionChanged += (_, _) =>
        {
            if (_suppressEvents || combo.SelectedIndex < 0) return;
            setter(options[combo.SelectedIndex].Value);
            Changed();
        };
        _refreshers.Add(() =>
        {
            var index = options.ToList().FindIndex(option => EqualityComparer<T>.Default.Equals(option.Value, getter()));
            combo.SelectedIndex = index < 0 ? 0 : index;
        });
        return combo;
    }

    private void AddCheck(Panel panel, string label, Func<bool> getter, Action<bool> setter)
    {
        var check = new CheckBox { Content = label, IsChecked = getter(), Margin = new Thickness(4, 5, 4, 5), VerticalAlignment = VerticalAlignment.Center };
        check.Checked += (_, _) => SetValue(true);
        check.Unchecked += (_, _) => SetValue(false);
        panel.Children.Add(check);
        _refreshers.Add(() => check.IsChecked = getter());

        void SetValue(bool value)
        {
            if (_suppressEvents) return;
            setter(value);
            Changed();
        }
    }

    private void AddColorField(Panel parent, string label, Func<string> getter, Action<string> setter)
    {
        var row = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 2, 0, 4) };
        var labelBlock = new TextBlock { Text = label, Width = 130, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
        DockPanel.SetDock(labelBlock, Dock.Right);
        row.Children.Add(labelBlock);
        var sample = new Border
        {
            Width = 34,
            Height = 30,
            Margin = new Thickness(0, 0, 7, 0),
            BorderBrush = Brushes.Gray,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3)
        };
        DockPanel.SetDock(sample, Dock.Left);
        row.Children.Add(sample);
        var box = new TextBox
        {
            Text = getter(),
            MinHeight = 32,
            Padding = new Thickness(7, 4, 7, 4),
            FlowDirection = FlowDirection.LeftToRight,
            TextAlignment = TextAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        box.TextChanged += (_, _) =>
        {
            if (_suppressEvents) return;
            if (TryParseColor(box.Text, out _))
            {
                setter(box.Text.Trim());
                sample.Background = BrushFromHex(box.Text);
                Changed();
            }
        };
        _refreshers.Add(() =>
        {
            box.Text = getter();
            sample.Background = BrushFromHex(getter());
        });
        row.Children.Add(box);
        parent.Children.Add(row);
    }

    private void PickLogo()
    {
        var dialog = new OpenFileDialog
        {
            Title = "اختيار شعار المتجر",
            Filter = "صور|*.png;*.jpg;*.jpeg;*.bmp;*.gif|كل الملفات|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;
        CurrentSettings.LogoPath = dialog.FileName;
        RefreshControls();
        UpdateLogoPreview();
        Changed();
    }

    private void PickBackupFolder()
    {
        var info = new BrowseInfo
        {
            hwndOwner = new WindowInteropHelper(this).Handle,
            lpszTitle = "اختر مجلد النسخ الاحتياطي",
            ulFlags = BrowseForFolderFlags.ReturnOnlyFileSystemDirectories | BrowseForFolderFlags.NewDialogStyle
        };
        var displayName = Marshal.AllocHGlobal(520);
        info.pszDisplayName = displayName;
        IntPtr item;
        try
        {
            item = SHBrowseForFolderW(ref info);
        }
        finally
        {
            Marshal.FreeHGlobal(displayName);
        }
        if (item == IntPtr.Zero) return;
        try
        {
            var path = new StringBuilder(1024);
            if (SHGetPathFromIDListW(item, path) && path.Length > 0)
            {
                CurrentSettings.BackupFolder = path.ToString();
                RefreshControls();
                Changed();
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(item);
        }
    }

    private void Changed(bool fireEvent = true)
    {
        RefreshPreviews();
        if (fireEvent)
            RaisePreviewChanged();
    }

    private void RaisePreviewChanged() => PreviewChanged?.Invoke(SettingsService.Copy(CurrentSettings));

    private void RefreshControls()
    {
        _suppressEvents = true;
        try
        {
            foreach (var refresh in _refreshers)
                refresh();
            UpdateLogoPreview();
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private void RefreshPreviews()
    {
        var fontFamily = new FontFamily(FontFamilyName(CurrentSettings.ArabicFont));
        var fontWeight = CurrentSettings.GlobalFontWeight switch
        {
            SettingsFontWeight.Light => FontWeights.Light,
            SettingsFontWeight.Bold => FontWeights.Bold,
            _ => FontWeights.Medium
        };
        if (_appearancePreviewText is not null)
        {
            _appearancePreviewText.FontFamily = fontFamily;
            _appearancePreviewText.FontSize = CurrentSettings.GlobalFontSize;
            _appearancePreviewText.FontWeight = fontWeight;
        }
        if (_fontSizeValue is not null)
            _fontSizeValue.Text = CurrentSettings.GlobalFontSize.ToString("0");
        if (_appearancePreview is not null)
        {
            var (background, foreground, accent) = ThemeColors(CurrentSettings.Theme);
            _appearancePreview.Background = new SolidColorBrush(background);
            _appearancePreview.BorderBrush = new SolidColorBrush(accent);
            if (_appearancePreviewText is not null)
                _appearancePreviewText.Foreground = new SolidColorBrush(foreground);
            Background = new SolidColorBrush(background);
        }
        if (_invoicePreview is not null && _invoicePreviewText is not null)
        {
            _invoicePreview.Width = CurrentSettings.InvoiceTemplate switch
            {
                InvoiceTemplateOption.Mm80 => 260,
                InvoiceTemplateOption.A5 => 410,
                InvoiceTemplateOption.A4 => 590,
                InvoiceTemplateOption.Modern => 500,
                _ => 520
            };
            _invoicePreview.Background = BrushFromHex(CurrentSettings.InvoiceBackgroundColor);
            _invoicePreview.BorderBrush = BrushFromHex(CurrentSettings.InvoicePrimaryColor);
            _invoicePreviewText.Foreground = BrushFromHex(CurrentSettings.InvoiceTextColor);
            _invoicePreviewText.FontFamily = fontFamily;
            _invoicePreviewText.FontSize = CurrentSettings.GlobalFontSize;
            _invoicePreviewText.FontWeight = fontWeight;
            _invoicePreviewText.Text = BuildInvoicePreviewText();
        }
    }

    private string BuildInvoicePreviewText()
    {
        var lines = new List<string> { "فاتورة مبيعات", CurrentSettings.StoreName.Length == 0 ? "اسم المتجر — ١٢٣٤٥٦" : CurrentSettings.StoreName };
        if (CurrentSettings.ShowInvoiceLogo && !string.IsNullOrWhiteSpace(CurrentSettings.LogoPath))
            lines.Add("[شعار المتجر]");
        if (CurrentSettings.ShowInvoiceTaxId && !string.IsNullOrWhiteSpace(CurrentSettings.TaxId))
            lines.Add($"الرقم الضريبي: {CurrentSettings.TaxId}");
        if (CurrentSettings.ShowInvoiceCommercialRegister && !string.IsNullOrWhiteSpace(CurrentSettings.CommercialRegister))
            lines.Add($"السجل التجاري: {CurrentSettings.CommercialRegister}");
        lines.Add("الإجمالي: ١٬٢٥٠٫٠٠ ج.م");
        if (CurrentSettings.ShowInvoiceFooter)
            lines.Add(CurrentSettings.CustomInvoiceFooter);
        return string.Join(Environment.NewLine, lines);
    }

    private void UpdateLogoPreview()
    {
        if (_logoPreview is null) return;
        _logoPreview.Source = null;
        if (string.IsNullOrWhiteSpace(CurrentSettings.LogoPath) || !File.Exists(CurrentSettings.LogoPath)) return;
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(CurrentSettings.LogoPath, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            _logoPreview.Source = bitmap;
        }
        catch (Exception)
        {
            _logoPreview.Source = null;
        }
    }

    private static ProgramSettings Normalize(ProgramSettings settings)
    {
        if (!Enum.IsDefined(settings.Theme)) settings.Theme = AppTheme.Default;
        if (!Enum.IsDefined(settings.ArabicFont)) settings.ArabicFont = ArabicFontOption.Cairo;
        if (!Enum.IsDefined(settings.GlobalFontWeight)) settings.GlobalFontWeight = SettingsFontWeight.Medium;
        if (!Enum.IsDefined(settings.InvoiceTemplate)) settings.InvoiceTemplate = InvoiceTemplateOption.A4;
        settings.GlobalFontSize = double.IsFinite(settings.GlobalFontSize) ? Math.Clamp(settings.GlobalFontSize, 12, 20) : 14;
        settings.StoreName ??= string.Empty;
        settings.ManagerName ??= string.Empty;
        settings.Phone ??= string.Empty;
        settings.Address ??= string.Empty;
        settings.TaxId ??= string.Empty;
        settings.CommercialRegister ??= string.Empty;
        settings.LogoPath ??= string.Empty;
        settings.CustomInvoiceFooter ??= string.Empty;
        settings.BackupFolder ??= string.Empty;
        settings.PosGrossAmountColor = NormalizeColor(settings.PosGrossAmountColor, "#FF1B5E20");
        settings.PosNetAmountColor = NormalizeColor(settings.PosNetAmountColor, "#FF1565C0");
        settings.PosPaidAmountColor = NormalizeColor(settings.PosPaidAmountColor, "#FF00897B");
        settings.PosRemainingAmountColor = NormalizeColor(settings.PosRemainingAmountColor, "#FFE65100");
        settings.PosPreviousBalanceColor = NormalizeColor(settings.PosPreviousBalanceColor, "#FF6A1B9A");
        settings.PosGrossAmountBackground = NormalizeColor(settings.PosGrossAmountBackground, "#00FFFFFF");
        settings.PosNetAmountBackground = NormalizeColor(settings.PosNetAmountBackground, "#00FFFFFF");
        settings.PosPaidAmountBackground = NormalizeColor(settings.PosPaidAmountBackground, "#00FFFFFF");
        settings.PosRemainingAmountBackground = NormalizeColor(settings.PosRemainingAmountBackground, "#00FFFFFF");
        settings.PosPreviousBalanceBackground = NormalizeColor(settings.PosPreviousBalanceBackground, "#00FFFFFF");
        settings.InvoicePrimaryColor = NormalizeColor(settings.InvoicePrimaryColor, "#FF1A6B8A");
        settings.InvoiceTextColor = NormalizeColor(settings.InvoiceTextColor, "#FF263238");
        settings.InvoiceBackgroundColor = NormalizeColor(settings.InvoiceBackgroundColor, "#FFFFFFFF");
        return settings;
    }

    private static string NormalizeColor(string? value, string fallback) =>
        !string.IsNullOrWhiteSpace(value) && TryParseColor(value, out _) ? value.Trim() : fallback;

    private static string FontFamilyName(ArabicFontOption font) => font switch
    {
        ArabicFontOption.Tajawal => "Tajawal",
        ArabicFontOption.Almarai => "Almarai",
        ArabicFontOption.IBM_Plex_Sans_Arabic => "IBM Plex Sans Arabic",
        ArabicFontOption.Changa => "Changa",
        ArabicFontOption.Amiri => "Amiri",
        _ => "Cairo"
    };

    private static (Color Background, Color Foreground, Color Accent) ThemeColors(AppTheme theme) => theme switch
    {
        AppTheme.MidnightBlue => (Color.FromRgb(23, 35, 57), Colors.White, Color.FromRgb(72, 157, 211)),
        AppTheme.CleanLight => (Color.FromRgb(250, 251, 252), Color.FromRgb(38, 50, 56), Color.FromRgb(26, 107, 138)),
        AppTheme.EmeraldDark => (Color.FromRgb(24, 43, 37), Colors.White, Color.FromRgb(56, 161, 105)),
        AppTheme.SlateModern => (Color.FromRgb(45, 55, 72), Colors.White, Color.FromRgb(129, 140, 248)),
        _ => (Color.FromRgb(244, 246, 248), Color.FromRgb(38, 50, 56), Color.FromRgb(26, 107, 138))
    };

    private static bool TryParseColor(string value, out Color color)
    {
        try
        {
            var parsed = ColorConverter.ConvertFromString(value.Trim());
            if (parsed is Color result)
            {
                color = result;
                return true;
            }
        }
        catch (FormatException) { }
        catch (NotSupportedException) { }
        color = Colors.Transparent;
        return false;
    }

    private static SolidColorBrush BrushFromHex(string value)
    {
        return TryParseColor(value, out var color)
            ? new SolidColorBrush(color)
            : new SolidColorBrush(Colors.Transparent);
    }

    private static StackPanel NewTabContent() => new() { Margin = new Thickness(16), MinWidth = 700 };

    private static UIElement WrapScrollable(UIElement content) => new ScrollViewer
    {
        Content = content,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };

    private static TextBlock Heading(string text) => new()
    {
        Text = text,
        FontSize = 16,
        FontWeight = FontWeights.Bold,
        Margin = new Thickness(0, 2, 0, 8)
    };

    private static Button MakeButton(string text, bool primary) => new()
    {
        Content = text,
        Padding = new Thickness(14, 7, 14, 7),
        Margin = new Thickness(0, 0, 8, 0),
        MinWidth = 110,
        Background = primary ? new SolidColorBrush(Color.FromRgb(26, 107, 138)) : new SolidColorBrush(Color.FromRgb(235, 238, 241)),
        Foreground = primary ? Brushes.White : Brushes.Black,
        BorderBrush = new SolidColorBrush(Color.FromRgb(205, 211, 216))
    };

    [Flags]
    private enum BrowseForFolderFlags : uint
    {
        ReturnOnlyFileSystemDirectories = 0x0001,
        NewDialogStyle = 0x0040
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct BrowseInfo
    {
        public IntPtr hwndOwner;
        public IntPtr pidlRoot;
        public IntPtr pszDisplayName;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszTitle;
        public BrowseForFolderFlags ulFlags;
        public IntPtr lpfn;
        public IntPtr lParam;
        public int iImage;
    }

    [DllImport("shell32.dll", EntryPoint = "SHBrowseForFolderW", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHBrowseForFolderW(ref BrowseInfo browseInfo);

    [DllImport("shell32.dll", EntryPoint = "SHGetPathFromIDListW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SHGetPathFromIDListW(IntPtr itemIdList, StringBuilder path);
}
