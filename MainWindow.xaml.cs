using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AlTajerPro.Models;
using AlTajerPro.Services;
using AlTajerPro.Views;

namespace AlTajerPro;

public partial class MainWindow : Window
{
    public static readonly RoutedUICommand NewInvoiceCommand = new("فاتورة جديدة", nameof(NewInvoiceCommand), typeof(MainWindow));
    public static readonly RoutedUICommand SaveCommand = new("حفظ", nameof(SaveCommand), typeof(MainWindow));
    public static readonly RoutedUICommand PrintCommand = new("طباعة", nameof(PrintCommand), typeof(MainWindow));
    public static readonly RoutedUICommand SearchCommand = new("بحث", nameof(SearchCommand), typeof(MainWindow));
    public static readonly RoutedUICommand TogglePanelCommand = new("إظهار أو إخفاء لوحة المعلومات", nameof(TogglePanelCommand), typeof(MainWindow));

    private readonly LicensingService _licensing;
    private readonly StoreRepository _repository;
    private readonly SettingsService _settingsService;
    private ProgramSettings _settings;
    private List<Item> _allItems = new();
    private List<Customer> _allCustomers = new();
    private int _invoiceSequence = 482;
    private bool _panelVisible = true;
    private bool _overpaymentPromptOpen;
    private bool _suppressPaidPrompt;
    private OverpaymentChoice? _overpaymentChoice;
    private string? _overpaymentDisposition;

    public ObservableCollection<InvoiceLine> InvoiceLines { get; } = new();
    public ObservableCollection<CustomerRow> Customers { get; } = new();
    public ObservableCollection<Item> CatalogItems { get; } = new();

    public MainWindow(LicensingService licensing, StoreRepository repository, SettingsService settingsService, ProgramSettings settings)
    {
        _licensing = licensing;
        _repository = repository;
        _settingsService = settingsService;
        _settings = SettingsService.Copy(settings);
        InitializeComponent();
        DataContext = this;
        InvoiceLines.CollectionChanged += InvoiceLines_CollectionChanged;
        InvoiceDatePicker.SelectedDate = DateTime.Today;
        InvoiceNumberText.Text = NewInvoiceNumber();
        UpdateLicenseBadge();
        ApplySettings(_settings);
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        Loaded += async (_, _) => await LoadDataAsync();
    }

    private async Task LoadDataAsync()
    {
        try
        {
            await _repository.InitializeAsync();
            _allItems = (await _repository.GetItemsAsync()).ToList();
            _allCustomers = (await _repository.GetCustomersAsync()).ToList();
            RefreshCatalogGrid();
            RefreshCustomerChoices();
            RefreshQuickItems();
            await RefreshShortageCountAsync();
            StatusText.Text = $"تم تحميل {_allItems.Count} صنفاً من قاعدة البيانات. اكتب اسم الصنف أو امسح الباركود.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "تعذر تحميل بيانات الأصناف والعملاء.";
            MessageBox.Show(this, ex.Message, "خطأ في قاعدة البيانات", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task RefreshItemsAsync()
    {
        _allItems = (await _repository.GetItemsAsync()).ToList();
        RefreshCatalogGrid();
        RefreshQuickItems();
        await RefreshShortageCountAsync();
    }

    private void RefreshCatalogGrid()
    {
        var query = ItemCatalogSearchBox?.Text.Trim() ?? string.Empty;
        CatalogItems.Clear();
        foreach (var item in _allItems.Where(item => query.Length == 0 ||
                     item.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                     (item.Sku?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                     (item.Barcode?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)))
            CatalogItems.Add(item);
    }

    private void RefreshCustomerChoices()
    {
        if (CustomerCombo is null) return;
        CustomerCombo.SelectionChanged -= CustomerCombo_SelectionChanged;
        CustomerCombo.Items.Clear();
        CustomerCombo.Items.Add(new ComboBoxItem { Content = "عميل نقدي", Tag = null });
        foreach (var customer in _allCustomers)
        {
            CustomerCombo.Items.Add(new ComboBoxItem { Content = customer.Name, Tag = customer.Id });
        }
        CustomerCombo.SelectedIndex = 0;
        CustomerCombo.SelectionChanged += CustomerCombo_SelectionChanged;
        RefreshCustomerGrid();
        UpdateCustomerBalance();
    }

    private void RefreshCustomerGrid()
    {
        if (Customers is null) return;
        var query = CustomerSearchBox?.Text.Trim() ?? string.Empty;
        Customers.Clear();
        foreach (var customer in _allCustomers.Where(customer => query.Length == 0 ||
                     customer.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                     (customer.Phone?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                     customer.Id.ToString(CultureInfo.InvariantCulture).Contains(query, StringComparison.OrdinalIgnoreCase)))
            Customers.Add(new CustomerRow(customer.Id, customer.Name, customer.Phone ?? string.Empty, customer.Balance));
    }

    private void RefreshQuickItems()
    {
        if (QuickItemsPanel is null) return;
        QuickItemsPanel.Children.Clear();
        foreach (var item in _allItems.Where(x => x.QuickItem).Take(10))
        {
            var button = new Button
            {
                Content = item.Name,
                Tag = item,
                ToolTip = $"قطعة {item.SellingPrice:N2} ج.م | المتاح {item.Stock:N2}",
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(2),
                MinHeight = 30
            };
            button.Click += async (_, _) => await AddItemWithUnitChoiceAsync(item);
            QuickItemsPanel.Children.Add(button);
        }
    }

    private async Task RefreshShortageCountAsync()
    {
        var shortages = await _repository.GetShortageItemsAsync();
        ShortageCountText.Text = shortages.Count.ToString(CultureInfo.CurrentCulture);
        ShortageAlertText.Content = $"•  {shortages.Count} صنف وصل حد الطلب";
        ShortageCountBadge.Visibility = shortages.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void InvoiceLines_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
            foreach (InvoiceLine line in e.OldItems) line.PropertyChanged -= InvoiceLine_PropertyChanged;
        if (e.NewItems is not null)
            foreach (InvoiceLine line in e.NewItems) line.PropertyChanged += InvoiceLine_PropertyChanged;
        RenumberLines();
        UpdateTotals();
    }

    private void InvoiceLine_PropertyChanged(object? sender, PropertyChangedEventArgs e) => UpdateTotals();

    private void RenumberLines()
    {
        for (var index = 0; index < InvoiceLines.Count; index++) InvoiceLines[index].Number = index + 1;
    }

    private void UpdateTotals()
    {
        if (SubtotalText is null) return;
        var gross = InvoiceLines.Sum(line => line.Quantity * line.UnitPrice);
        var discounts = InvoiceLines.Sum(line => line.Discount);
        var net = Math.Max(0m, gross - discounts);
        SubtotalText.Text = FormatAmount(gross);
        DiscountTotalText.Text = FormatAmount(discounts);
        GrandTotalText.Text = FormatAmount(net) + " ج.م";
        UpdateRemainingAndMaybePrompt(net);
    }

    private void UpdateRemainingAndMaybePrompt(decimal net)
    {
        if (PaidAmountBox is null) return;
        var paid = ParseMoney(PaidAmountBox.Text);
        var remaining = Math.Max(0m, net - Math.Min(paid, net));
        RemainingText.Text = FormatAmount(remaining) + " ج.م";
        if (paid <= net)
        {
            _overpaymentChoice = null;
            _overpaymentDisposition = null;
            return;
        }
        if (_suppressPaidPrompt || _overpaymentPromptOpen) return;
        _overpaymentPromptOpen = true;
        try
        {
            var dialog = new OverpaymentWindow(paid - net) { Owner = this };
            if (dialog.ShowDialog() == true && dialog.Choice is { } choice)
            {
                _overpaymentChoice = choice;
                _overpaymentDisposition = choice switch
                {
                    OverpaymentChoice.ApplyToPreviousBalance => "خصم من الحساب السابق",
                    OverpaymentChoice.KeepAsCustomerCredit => "إضافة رصيد دائن",
                    _ => "إرجاع نقدي"
                };
                StatusText.Text = choice switch
                {
                    OverpaymentChoice.HandCash => "سيُعاد المبلغ الزائد للعميل نقداً عند إتمام البيع.",
                    OverpaymentChoice.ApplyToPreviousBalance => "سيُخصم المبلغ الزائد من رصيد العميل السابق.",
                    _ => "سيُسجل المبلغ الزائد كرصد دائن للعميل."
                };
            }
        }
        finally { _overpaymentPromptOpen = false; }
    }

    private static string FormatAmount(decimal amount) => amount.ToString("N2", CultureInfo.CurrentCulture);

    private string NewInvoiceNumber() => $"SAL-{DateTime.Today:yyyy}-{++_invoiceSequence:D5}";

    private void NewInvoice_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        _suppressPaidPrompt = true;
        _overpaymentChoice = null;
        _overpaymentDisposition = null;
        InvoiceLines.Clear();
        InvoiceNumberText.Text = NewInvoiceNumber();
        InvoiceDatePicker.SelectedDate = DateTime.Today;
        PaidAmountBox.Text = "0";
        _suppressPaidPrompt = false;
        if (CustomerCombo.Items.Count > 0) CustomerCombo.SelectedIndex = 0;
        WorkspaceTabs.SelectedIndex = 0;
        StatusText.Text = "تم فتح فاتورة جديدة.";
        ItemSearchBox.Focus();
    }

    private async void Save_Executed(object sender, ExecutedRoutedEventArgs e) => await SaveInvoiceAsync();

    private async Task SaveInvoiceAsync(bool printAfterSave = false)
    {
        InvoiceGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        InvoiceGrid.CommitEdit(DataGridEditingUnit.Row, true);
        if (InvoiceLines.Count == 0)
        {
            MessageBox.Show(this, "أضف صنفاً واحداً على الأقل قبل حفظ الفاتورة.", "الفاتورة فارغة", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var netTotal = InvoiceLines.Sum(line => line.LineTotal);
        var paidTotal = ParseMoney(PaidAmountBox.Text);
        if (paidTotal > netTotal && _overpaymentChoice is null)
        {
            MessageBox.Show(this, "اختر طريقة معالجة المبلغ الزائد قبل حفظ الفاتورة.", "معالجة المبلغ الزائد", MessageBoxButton.OK, MessageBoxImage.Warning);
            UpdateRemainingAndMaybePrompt(netTotal);
            return;
        }
        if ((_overpaymentChoice is OverpaymentChoice.ApplyToPreviousBalance or OverpaymentChoice.KeepAsCustomerCredit) && GetSelectedCustomerId() is null)
        {
            MessageBox.Show(this, "اختر عميلاً لتسجيل المبلغ الزائد على حسابه.", "اختيار العميل مطلوب", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var drafts = InvoiceLines.Select(line => new InvoiceLineDraft
            {
                ItemId = line.ItemId,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                Discount = line.Discount,
                UnitMultiplier = line.UnitMultiplier,
                Unit = line.Unit
            }).ToList();
            var paymentMethod = (PaymentMethodCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "نقدي";
            var request = new CreateInvoiceRequest
            {
                InvoiceNumber = InvoiceNumberText.Text,
                CustomerId = GetSelectedCustomerId(),
                InvoiceDate = InvoiceDatePicker.SelectedDate ?? DateTime.Today,
                PaidAmount = paidTotal,
                PaymentMethod = paymentMethod,
                OverpaymentDisposition = _overpaymentDisposition,
                Lines = drafts
            };
            var id = await _repository.CreateInvoiceAsync(request);
            StatusText.Text = $"تم حفظ الفاتورة رقم {id} وتحديث المخزون والأرصدة.";
            MessageBox.Show(this, "تم حفظ الفاتورة وخصم الكميات من المخزون بنجاح.", "تم الحفظ", MessageBoxButton.OK, MessageBoxImage.Information);
            if (printAfterSave)
            {
                try { Print_Executed(this, new ExecutedRoutedEventArgs(PrintCommand, null)); }
                catch (Exception printError)
                {
                    MessageBox.Show(this, $"تم حفظ الفاتورة، لكن تعذرت طباعتها: {printError.Message}", "تعذر الطباعة", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            NewInvoice_Executed(this, new ExecutedRoutedEventArgs(NewInvoiceCommand, null));
            await RefreshItemsAsync();
            _allCustomers = (await _repository.GetCustomersAsync()).ToList();
            RefreshCustomerChoices();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"تعذر حفظ الفاتورة: {ex.Message}", "خطأ في الحفظ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Print_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        if (InvoiceLines.Count == 0)
        {
            MessageBox.Show(this, "أضف صنفاً واحداً على الأقل قبل طباعة الفاتورة.", "الطباعة", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var document = new FlowDocument
        {
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = Application.Current.Resources["AppFontFamily"] as FontFamily ?? new FontFamily("Segoe UI"),
            FontSize = Math.Clamp(_settings.GlobalFontSize, 10, 20),
            PagePadding = new Thickness(28),
            Foreground = ParseBrush(_settings.InvoiceTextColor, Color.FromRgb(38, 50, 56))
        };
        switch (_settings.InvoiceTemplate)
        {
            case InvoiceTemplateOption.Mm80: document.PageWidth = 302.4; document.PageHeight = 900; break;
            case InvoiceTemplateOption.A5: document.PageWidth = 419.5; document.PageHeight = 595.3; break;
            default: document.PageWidth = 793.7; document.PageHeight = 1122.5; break;
        }
        var primary = ParseBrush(_settings.InvoicePrimaryColor, Color.FromRgb(26, 107, 138));

        if (_settings.ShowInvoiceLogo && !string.IsNullOrWhiteSpace(_settings.LogoPath) && File.Exists(_settings.LogoPath))
        {
            try
            {
                var logo = new BitmapImage();
                logo.BeginInit();
                logo.CacheOption = BitmapCacheOption.OnLoad;
                logo.UriSource = new Uri(_settings.LogoPath, UriKind.Absolute);
                logo.EndInit();
                logo.Freeze();
                document.Blocks.Add(new BlockUIContainer(new Image { Source = logo, Width = 110, Height = 60, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center }));
            }
            catch (Exception) { /* Ignore an unavailable logo and keep printing the invoice. */ }
        }

        var storeTitle = string.IsNullOrWhiteSpace(_settings.StoreName) ? "AL-TAJER PRO | فاتورة مبيعات" : _settings.StoreName;
        document.Blocks.Add(new Paragraph(new Run(storeTitle)) { FontSize = 20, FontWeight = FontWeights.Bold, Foreground = primary, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 6) });
        var storeDetails = new List<string>();
        if (!string.IsNullOrWhiteSpace(_settings.ManagerName)) storeDetails.Add(_settings.ManagerName);
        if (!string.IsNullOrWhiteSpace(_settings.Phone)) storeDetails.Add(_settings.Phone);
        if (!string.IsNullOrWhiteSpace(_settings.Address)) storeDetails.Add(_settings.Address);
        if (_settings.ShowInvoiceTaxId && !string.IsNullOrWhiteSpace(_settings.TaxId)) storeDetails.Add($"الرقم الضريبي: {_settings.TaxId}");
        if (_settings.ShowInvoiceCommercialRegister && !string.IsNullOrWhiteSpace(_settings.CommercialRegister)) storeDetails.Add($"السجل التجاري: {_settings.CommercialRegister}");
        if (storeDetails.Count > 0)
            document.Blocks.Add(new Paragraph(new Run(string.Join("  |  ", storeDetails))) { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 8) });
        var customerName = (CustomerCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "عميل نقدي";
        document.Blocks.Add(new Paragraph(new Run($"رقم الفاتورة: {InvoiceNumberText.Text}    التاريخ: {(InvoiceDatePicker.SelectedDate ?? DateTime.Today):yyyy-MM-dd}    العميل: {customerName}")) { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 4, 0, 8) });

        var table = new Table { CellSpacing = 0 };
        for (var index = 0; index < 6; index++) table.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        var rows = new TableRowGroup();
        table.RowGroups.Add(rows);
        var header = new TableRow { Background = primary, Foreground = Brushes.White, FontWeight = FontWeights.Bold };
        foreach (var label in new[] { "الصنف", "الوحدة", "الكمية", "السعر", "الخصم", "الإجمالي" })
            header.Cells.Add(new TableCell(new Paragraph(new Run(label)) { TextAlignment = TextAlignment.Center, Margin = new Thickness(2) }));
        rows.Rows.Add(header);
        foreach (var line in InvoiceLines)
        {
            var row = new TableRow();
            foreach (var value in new[] { line.ProductName, line.Unit, line.Quantity.ToString("N2", CultureInfo.CurrentCulture), FormatAmount(line.UnitPrice), FormatAmount(line.Discount), FormatAmount(line.LineTotal) })
                row.Cells.Add(new TableCell(new Paragraph(new Run(value)) { TextAlignment = TextAlignment.Center, Margin = new Thickness(2) }));
            rows.Rows.Add(row);
        }
        document.Blocks.Add(table);
        var gross = InvoiceLines.Sum(line => line.Quantity * line.UnitPrice);
        var discount = InvoiceLines.Sum(line => line.Discount);
        var net = Math.Max(0m, gross - discount);
        var paid = ParseMoney(PaidAmountBox.Text);
        var totals = $"الإجمالي: {FormatAmount(gross)} ج.م    الخصم: {FormatAmount(discount)} ج.م    الصافي: {FormatAmount(net)} ج.م    المدفوع: {FormatAmount(Math.Min(paid, net))} ج.م    المتبقي: {FormatAmount(Math.Max(0m, net - paid))} ج.م";
        document.Blocks.Add(new Paragraph(new Run(totals)) { TextAlignment = TextAlignment.Center, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 4) });
        if (_settings.ShowInvoiceFooter)
            document.Blocks.Add(new Paragraph(new Run(_settings.CustomInvoiceFooter)) { TextAlignment = TextAlignment.Center, Foreground = primary, Margin = new Thickness(0, 8, 0, 0) });

        var printer = new PrintDialog();
        if (printer.ShowDialog() == true)
            printer.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, $"فاتورة {InvoiceNumberText.Text}");
    }

    private void Search_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        if (WorkspaceTabs.SelectedItem == CustomersTab)
        {
            CustomerSearchBox.Focus();
            CustomerSearchBox.SelectAll();
        }
        else
        {
            ItemSearchBox.Focus();
            ItemSearchBox.SelectAll();
        }
    }

    private void TogglePanel_Executed(object sender, ExecutedRoutedEventArgs e) => ToggleInfoPanel();
    private void TogglePanelButton_Click(object sender, RoutedEventArgs e) => ToggleInfoPanel();
    private void ToggleInfoPanel()
    {
        _panelVisible = !_panelVisible;
        InfoPanel.Visibility = _panelVisible ? Visibility.Visible : Visibility.Collapsed;
        InfoColumn.Width = _panelVisible ? new GridLength(250) : new GridLength(0);
    }

    private void CustomersTab_Click(object sender, RoutedEventArgs e) => WorkspaceTabs.SelectedItem = CustomersTab;
    private void ItemsTab_Click(object sender, RoutedEventArgs e) => WorkspaceTabs.SelectedItem = ItemsTab;
    private async void AddLine_Click(object sender, RoutedEventArgs e)
    {
        if (_allItems.Count == 0) { await NewItemAsync(); return; }
        await OpenQuickPickerAsync();
    }

    private void RemoveLine_Click(object sender, RoutedEventArgs e)
    {
        if (InvoiceGrid.SelectedItem is InvoiceLine selected) InvoiceLines.Remove(selected);
        else StatusText.Text = "حدد سطراً في جدول الفاتورة أولاً.";
    }

    private async void SavePrint_Click(object sender, RoutedEventArgs e) => await SaveInvoiceAsync(printAfterSave: true);

    private void Cancel_Click(object sender, RoutedEventArgs e) => NewInvoice_Executed(sender, new ExecutedRoutedEventArgs(NewInvoiceCommand, null));
    private void Notes_Click(object sender, RoutedEventArgs e) => MessageBox.Show(this, "تُحفظ الملاحظات ضمن الفاتورة عند استكمال حقل الملاحظات.", "ملاحظات", MessageBoxButton.OK, MessageBoxImage.Information);
    private void Help_Click(object sender, RoutedEventArgs e) => MessageBox.Show(this, "الدعم الفني: م/ وائل الجمال — 01222355769", "الدعم الفني", MessageBoxButton.OK, MessageBoxImage.Information);
    private void Placeholder_Click(object sender, RoutedEventArgs e) => StatusText.Text = "هذه الشاشة قابلة للتوسعة ضمن وحدات النظام.";
    private async void NewCustomer_Click(object sender, RoutedEventArgs e)
    {
        var editor = new CustomerEditorWindow { Owner = this };
        if (editor.ShowDialog() != true || editor.ResultCustomer is null) return;
        try
        {
            var id = await _repository.SaveCustomerAsync(editor.ResultCustomer);
            _allCustomers = (await _repository.GetCustomersAsync()).ToList();
            RefreshCustomerChoices();
            for (var index = 0; index < CustomerCombo.Items.Count; index++)
                if (CustomerCombo.Items[index] is ComboBoxItem option && option.Tag is long optionId && optionId == id)
                {
                    CustomerCombo.SelectedIndex = index;
                    break;
                }
            WorkspaceTabs.SelectedItem = CustomersTab;
            StatusText.Text = $"تم حفظ العميل «{editor.ResultCustomer.Name}» برقم {id}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"تعذر حفظ العميل: {ex.Message}", "خطأ في حفظ العميل", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
    private void CustomerSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) RefreshCustomerGrid();
    }
    private void Activation_Click(object sender, RoutedEventArgs e)
    {
        new ActivationWindow(_licensing) { Owner = this }.ShowDialog();
        UpdateLicenseBadge();
    }
    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private async void ItemSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded || ItemSearchBox.Text.Length == 0) { ItemSuggestionsPopup.IsOpen = false; return; }
        var query = NormalizeDigits(ItemSearchBox.Text.Trim());
        var matches = _allItems.Where(item => item.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                (item.Sku?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (item.Barcode?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
            .Take(12)
            .Select(item => new ItemSearchSuggestion(item, $"{item.Name}  | قطعة {item.SellingPrice:N2} ج.م | دستة {item.DozenPrice:N2} ج.م | متاح {item.Stock:N2}"))
            .ToList();
        if (matches.Count == 0 && query.Length >= 8)
        {
            var barcodeMatch = _allItems.FirstOrDefault(item => string.Equals(item.Barcode, query, StringComparison.OrdinalIgnoreCase));
            if (barcodeMatch is not null) { await AddItemWithUnitChoiceAsync(barcodeMatch); ItemSearchBox.Clear(); return; }
        }
        ItemSuggestionList.ItemsSource = matches;
        ItemSuggestionsPopup.IsOpen = matches.Count > 0;
    }

    private async void ItemSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && ItemSuggestionsPopup.IsOpen)
        {
            ItemSuggestionList.SelectedIndex = Math.Clamp(ItemSuggestionList.SelectedIndex + 1, 0, Math.Max(0, ItemSuggestionList.Items.Count - 1));
            ItemSuggestionList.Focus(); e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            var suggestion = ItemSuggestionList.SelectedItem as ItemSearchSuggestion ?? ItemSuggestionList.Items.Cast<object>().OfType<ItemSearchSuggestion>().FirstOrDefault();
            if (suggestion is not null) { await AddItemWithUnitChoiceAsync(suggestion.Item); ItemSuggestionsPopup.IsOpen = false; ItemSearchBox.Clear(); e.Handled = true; }
        }
        else if (e.Key == Key.Escape) ItemSuggestionsPopup.IsOpen = false;
    }

    private async void ItemSuggestionList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ItemSuggestionList.SelectedItem is not ItemSearchSuggestion suggestion || !Keyboard.IsKeyDown(Key.Enter)) return;
        await AddItemWithUnitChoiceAsync(suggestion.Item);
        ItemSuggestionsPopup.IsOpen = false;
        ItemSearchBox.Clear();
    }

    private async void ItemSuggestionList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (ItemSuggestionList.SelectedItem is not ItemSearchSuggestion suggestion) return;
        await AddItemWithUnitChoiceAsync(suggestion.Item);
        ItemSuggestionsPopup.IsOpen = false;
        ItemSearchBox.Clear();
        ItemSearchBox.Focus();
    }

    private async Task AddItemWithUnitChoiceAsync(Item item)
    {
        if (item.Stock <= 0)
        {
            MessageBox.Show(this, "لا توجد كمية متاحة من هذا الصنف.", "مخزون غير كافٍ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var dialog = new UnitSelectionWindow(item) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        var isDozen = dialog.SellByDozen;
        var line = new InvoiceLine(item, InvoiceLines.Count + 1, isDozen);
        InvoiceLines.Add(line);
        InvoiceGrid.SelectedItem = line;
        InvoiceGrid.ScrollIntoView(line);
        InvoiceGrid.Focus();
        await Task.CompletedTask;
    }

    private void InvoiceGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && InvoiceGrid.SelectedItem is InvoiceLine line)
        {
            line.ToggleUnit();
            e.Handled = true;
        }
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F2)
        {
            _ = OpenQuickPickerAsync();
            e.Handled = true;
        }
    }

    private async void QuickPicker_Click(object sender, RoutedEventArgs e) => await OpenQuickPickerAsync();
    private async Task OpenQuickPickerAsync()
    {
        var dialog = new QuickItemsWindow(_allItems) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        if (dialog.Action == QuickPickerAction.CreateNew) { await NewItemAsync(); return; }
        if (dialog.SelectedItem is null) return;
        if (dialog.Action == QuickPickerAction.Edit) { await SaveEditedItemAsync(dialog.SelectedItem); return; }
        await AddItemWithUnitChoiceAsync(dialog.SelectedItem);
    }

    private async void NewItem_Click(object sender, RoutedEventArgs e) => await NewItemAsync();
    private async Task NewItemAsync()
    {
        string barcode;
        do { barcode = BarcodeService.GenerateEan13(); }
        while (await _repository.BarcodeExistsAsync(barcode));
        var dialog = new ItemEditorWindow(generatedBarcode: barcode) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.ResultItem is null) return;
        await SaveItemAsync(dialog.ResultItem);
    }

    private async void EditItem_Click(object sender, RoutedEventArgs e)
    {
        if (ItemsCatalogGrid.SelectedItem is not Item item)
        {
            MessageBox.Show(this, "حدد الصنف المطلوب تعديله.", "الأصناف", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        await SaveEditedItemAsync(item);
    }

    private async Task SaveEditedItemAsync(Item item)
    {
        var dialog = new ItemEditorWindow(item) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.ResultItem is null) return;
        await SaveItemAsync(dialog.ResultItem);
    }

    private async Task SaveItemAsync(Item item)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(item.Barcode) && await _repository.BarcodeExistsAsync(item.Barcode, item.Id == 0 ? null : item.Id))
            {
                MessageBox.Show(this, "هذا الباركود مستخدم بالفعل. أنشئ باركوداً جديداً أو اختر باركوداً فريداً.", "باركود مكرر", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var id = await _repository.SaveItemAsync(item);
            await RefreshItemsAsync();
            StatusText.Text = $"تم حفظ الصنف «{item.Name}» وتحديث الجدول (رقم {id}).";
            MessageBox.Show(this, "تم حفظ الصنف بنجاح.", "تم الحفظ", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"تعذر حفظ الصنف: {ex.Message}", "خطأ في حفظ الصنف", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void RefreshItems_Click(object sender, RoutedEventArgs e) => await RefreshItemsAsync();
    private void ItemCatalogSearchBox_TextChanged(object sender, TextChangedEventArgs e) { if (IsLoaded) RefreshCatalogGrid(); }

    private async void Shortages_Click(object sender, RoutedEventArgs e)
    {
        var items = await _repository.GetShortageItemsAsync();
        new ShortageWindow(items) { Owner = this }.ShowDialog();
    }
    private async void Shortages_Badge_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var items = await _repository.GetShortageItemsAsync();
        new ShortageWindow(items) { Owner = this }.ShowDialog();
    }

    private void CustomerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateCustomerBalance();
    private void UpdateCustomerBalance()
    {
        var id = GetSelectedCustomerId();
        var balance = id is null ? 0m : _allCustomers.FirstOrDefault(x => x.Id == id.Value)?.Balance ?? 0m;
        PreviousBalanceText.Text = FormatAmount(balance) + " ج.م";
        PreviousBalanceText.Foreground = ParseBrush(_settings.PosPreviousBalanceColor, balance > 0 ? Colors.Firebrick : balance < 0 ? Colors.ForestGreen : Colors.Gray);
        PreviousBalanceText.Visibility = _settings.ShowCustomerBalance && _settings.ShowPreviousBalance ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PaidAmount_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (PaidAmountBox is null || GrandTotalText is null) return;
        var net = InvoiceLines.Sum(line => line.LineTotal);
        UpdateRemainingAndMaybePrompt(net);
    }

    private long? GetSelectedCustomerId() => (CustomerCombo.SelectedItem as ComboBoxItem)?.Tag is long id ? id : null;

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(_settingsService, _settings) { Owner = this };
        dialog.PreviewChanged += preview =>
        {
            _settings = preview;
            ApplySettings(preview);
        };
        dialog.ShowDialog();
        if (dialog.WasSaved) _settings = SettingsService.Copy(dialog.CurrentSettings);
        ApplySettings(_settings);
        UpdateCustomerBalance();
    }

    private void ApplySettings(ProgramSettings settings)
    {
        _settings = SettingsService.Copy(settings);
        var palette = _settings.Theme switch
        {
            AppTheme.MidnightBlue => (Brand: Color.FromRgb(72, 157, 211), Dark: Color.FromRgb(34, 74, 106), Cyan: Color.FromRgb(37, 72, 93), Canvas: Color.FromRgb(23, 35, 57), Border: Color.FromRgb(55, 75, 101), Muted: Color.FromRgb(176, 193, 210)),
            AppTheme.EmeraldDark => (Brand: Color.FromRgb(56, 161, 105), Dark: Color.FromRgb(34, 100, 66), Cyan: Color.FromRgb(39, 76, 57), Canvas: Color.FromRgb(24, 43, 37), Border: Color.FromRgb(54, 84, 70), Muted: Color.FromRgb(178, 201, 188)),
            AppTheme.SlateModern => (Brand: Color.FromRgb(129, 140, 248), Dark: Color.FromRgb(70, 77, 148), Cyan: Color.FromRgb(72, 83, 117), Canvas: Color.FromRgb(45, 55, 72), Border: Color.FromRgb(77, 88, 105), Muted: Color.FromRgb(189, 197, 211)),
            _ => (Brand: Color.FromRgb(26, 107, 138), Dark: Color.FromRgb(20, 86, 111), Cyan: Color.FromRgb(221, 245, 251), Canvas: Color.FromRgb(244, 246, 248), Border: Color.FromRgb(220, 227, 232), Muted: Color.FromRgb(104, 121, 133))
        };
        SetBrushResource("BrandTealBrush", palette.Brand);
        SetBrushResource("BrandTealDarkBrush", palette.Dark);
        SetBrushResource("BrandCyanBrush", palette.Cyan);
        SetBrushResource("CanvasBrush", palette.Canvas);
        SetBrushResource("BorderBrushSoft", palette.Border);
        SetBrushResource("MutedBrush", palette.Muted);

        var fontName = _settings.ArabicFont switch
        {
            ArabicFontOption.Tajawal => "Tajawal",
            ArabicFontOption.Almarai => "Almarai",
            ArabicFontOption.IBM_Plex_Sans_Arabic => "IBM Plex Sans Arabic",
            ArabicFontOption.Changa => "Changa",
            ArabicFontOption.Amiri => "Amiri",
            _ => "Cairo"
        };
        Application.Current.Resources["AppFontFamily"] = new FontFamily(fontName + ", Segoe UI, Tahoma");
        Application.Current.Resources["AppFontSize"] = Math.Clamp(_settings.GlobalFontSize, 12, 20);
        Application.Current.Resources["AppFontWeight"] = _settings.GlobalFontWeight switch
        {
            SettingsFontWeight.Light => FontWeights.Light,
            SettingsFontWeight.Bold => FontWeights.Bold,
            _ => FontWeights.Medium
        };
        StoreNameText.Text = string.IsNullOrWhiteSpace(_settings.StoreName) ? "AL-TAJER PRO" : _settings.StoreName;
        StoreLogoImage.Source = null;
        StoreLogoImage.Visibility = Visibility.Collapsed;
        StoreInitialText.Visibility = Visibility.Visible;
        if (!string.IsNullOrWhiteSpace(_settings.LogoPath) && File.Exists(_settings.LogoPath))
        {
            try
            {
                var logo = new BitmapImage();
                logo.BeginInit();
                logo.CacheOption = BitmapCacheOption.OnLoad;
                logo.UriSource = new Uri(_settings.LogoPath, UriKind.Absolute);
                logo.EndInit();
                logo.Freeze();
                StoreLogoImage.Source = logo;
                StoreLogoImage.Visibility = Visibility.Visible;
                StoreInitialText.Visibility = Visibility.Collapsed;
            }
            catch (Exception) { /* Keep the built-in mark when a configured logo cannot load. */ }
        }
        Background = new SolidColorBrush(palette.Canvas);
        SubtotalText.Foreground = ParseBrush(_settings.PosGrossAmountColor, palette.Brand);
        SubtotalText.Background = ParseBrush(_settings.PosGrossAmountBackground, Colors.Transparent);
        GrandTotalText.Foreground = ParseBrush(_settings.PosNetAmountColor, palette.Brand);
        GrandTotalText.Background = ParseBrush(_settings.PosNetAmountBackground, Colors.Transparent);
        PaidAmountBox.Foreground = ParseBrush(_settings.PosPaidAmountColor, palette.Brand);
        PaidAmountBox.Background = ParseBrush(_settings.PosPaidAmountBackground, Colors.Transparent);
        RemainingText.Foreground = ParseBrush(_settings.PosRemainingAmountColor, palette.Brand);
        RemainingText.Background = ParseBrush(_settings.PosRemainingAmountBackground, Colors.Transparent);
        PreviousBalanceText.Foreground = ParseBrush(_settings.PosPreviousBalanceColor, palette.Brand);
        PreviousBalanceText.Background = ParseBrush(_settings.PosPreviousBalanceBackground, Colors.Transparent);
        PreviousBalanceText.Visibility = _settings.ShowCustomerBalance && _settings.ShowPreviousBalance ? Visibility.Visible : Visibility.Collapsed;
        QuickItemsContainer.Visibility = _settings.ShowQuickItems ? Visibility.Visible : Visibility.Collapsed;
        InvoiceNotesButton.Visibility = _settings.ShowInvoiceNotes ? Visibility.Visible : Visibility.Collapsed;
        DiscountTotalText.Visibility = _settings.ShowDiscount ? Visibility.Visible : Visibility.Collapsed;
        DiscountLabelText.Visibility = _settings.ShowDiscount ? Visibility.Visible : Visibility.Collapsed;
        if (InvoiceGrid.Columns.FirstOrDefault(x => Equals(x.Header, "الخصم")) is { } discountColumn)
            discountColumn.Visibility = _settings.ShowDiscount ? Visibility.Visible : Visibility.Collapsed;
        if (InvoiceGrid.Columns.FirstOrDefault(x => Equals(x.Header, "المتاح")) is { } stockColumn)
            stockColumn.Visibility = _settings.ShowStock ? Visibility.Visible : Visibility.Collapsed;
        if (InvoiceGrid.Columns.FirstOrDefault(x => Equals(x.Header, "كود الصنف")) is { } skuColumn)
            skuColumn.Visibility = _settings.ShowSku ? Visibility.Visible : Visibility.Collapsed;
        if (InvoiceGrid.Columns.FirstOrDefault(x => Equals(x.Header, "الباركود")) is { } barcodeColumn)
            barcodeColumn.Visibility = _settings.ShowBarcode ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetBrushResource(string key, Color color)
    {
        if (Application.Current.Resources[key] is SolidColorBrush brush && !brush.IsFrozen)
            brush.Color = color;
        else
            Application.Current.Resources[key] = new SolidColorBrush(color);
    }

    private static SolidColorBrush ParseBrush(string value, Color fallback)
    {
        try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)); }
        catch { return new SolidColorBrush(fallback); }
    }

    private void UpdateLicenseBadge()
    {
        var status = _licensing.GetStatus();
        LicenseBadgeText.Text = status.State switch
        {
            LicenseState.Trial => $"تجريبية · {status.TrialDaysRemaining} يوم",
            LicenseState.Lifetime => "نسخة مفعلة · دائمة",
            LicenseState.OneYear => "نسخة مفعلة · سنوية",
            LicenseState.Expired => "انتهت التجربة",
            _ => "حالة الترخيص غير صالحة"
        };
        LicenseBadgeBorder.Background = status.State is LicenseState.Lifetime or LicenseState.OneYear
            ? new SolidColorBrush(Color.FromRgb(39, 121, 82))
            : new SolidColorBrush(Color.FromRgb(151, 91, 18));
    }

    private static decimal ParseMoney(string? value)
    {
        var normalized = NormalizeDigits(value?.Trim() ?? string.Empty);
        if (decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.CurrentCulture, out var result)) return Math.Max(0, result);
        if (decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out result)) return Math.Max(0, result);
        return 0;
    }

    private static string NormalizeDigits(string value)
    {
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] is >= '٠' and <= '٩') chars[i] = (char)('0' + chars[i] - '٠');
            else if (chars[i] is >= '۰' and <= '۹') chars[i] = (char)('0' + chars[i] - '۰');
        }
        return new string(chars);
    }

    private sealed record ItemSearchSuggestion(Item Item, string Display);
}

public sealed class InvoiceLine : INotifyPropertyChanged
{
    private int _number;
    private decimal _quantity = 1;
    private decimal _discount;
    private decimal _unitPrice;
    private bool _isDozen;
    public Item Product { get; }
    public long ItemId => Product.Id;
    public int Number { get => _number; set => SetField(ref _number, value); }
    public string Code => Product.Sku ?? Product.Barcode ?? string.Empty;
    public string Barcode => Product.Barcode ?? string.Empty;
    public string ProductName => Product.Name;
    public string Unit => _isDozen ? "دستة" : Product.Unit;
    public decimal Quantity { get => _quantity; set { if (SetField(ref _quantity, value)) { OnPropertyChanged(nameof(LineTotal)); OnPropertyChanged(nameof(AvailableQuantity)); } } }
    public decimal UnitPrice { get => _unitPrice; private set { if (SetField(ref _unitPrice, value)) OnPropertyChanged(nameof(LineTotal)); } }
    public decimal Discount { get => _discount; set { if (SetField(ref _discount, value)) OnPropertyChanged(nameof(LineTotal)); } }
    public decimal LineTotal => Math.Max(0m, Quantity * UnitPrice - Discount);
    public int UnitMultiplier => _isDozen ? Product.UnitsPerDozen : 1;
    public decimal AvailableQuantity => _isDozen ? Product.Stock / Math.Max(1, Product.UnitsPerDozen) : Product.Stock;

    public InvoiceLine(Item product, int number, bool sellByDozen)
    {
        Product = product;
        _number = number;
        _isDozen = sellByDozen && product.DozenPrice > 0;
        _unitPrice = _isDozen ? product.DozenPrice : product.SellingPrice;
    }

    public void ToggleUnit()
    {
        if (Product.DozenPrice <= 0 || Product.UnitsPerDozen <= 0) return;
        _isDozen = !_isDozen;
        UnitPrice = _isDozen ? Product.DozenPrice : Product.SellingPrice;
        OnPropertyChanged(nameof(Unit));
        OnPropertyChanged(nameof(UnitMultiplier));
        OnPropertyChanged(nameof(AvailableQuantity));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class CustomerRow
{
    public CustomerRow(long id, string name, string phone, decimal balance) { Id = id; Code = id.ToString("D4", CultureInfo.InvariantCulture); Name = name; Phone = phone; Balance = balance.ToString("N2", CultureInfo.CurrentCulture); }
    public long Id { get; }
    public string Code { get; }
    public string Name { get; }
    public string Phone { get; }
    public string Balance { get; }
}
