using System.Text.Json;
using System.Text.Json.Serialization;

namespace AlTajerPro.Services;

public enum AppTheme
{
    Default,
    MidnightBlue,
    CleanLight,
    EmeraldDark,
    SlateModern
}

public enum ArabicFontOption
{
    Cairo,
    Tajawal,
    Almarai,
    IBM_Plex_Sans_Arabic,
    Changa,
    Amiri
}

public enum SettingsFontWeight
{
    Light,
    Medium,
    Bold
}

public enum InvoiceTemplateOption
{
    Mm80,
    A5,
    A4,
    Modern,
    Classic
}

/// <summary>All user-configurable store, appearance, POS, invoice, and backup settings.</summary>
public sealed class ProgramSettings
{
    public string StoreName { get; set; } = string.Empty;
    public string ManagerName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string TaxId { get; set; } = string.Empty;
    public string CommercialRegister { get; set; } = string.Empty;
    public string LogoPath { get; set; } = string.Empty;

    public AppTheme Theme { get; set; } = AppTheme.Default;
    public ArabicFontOption ArabicFont { get; set; } = ArabicFontOption.Cairo;
    public double GlobalFontSize { get; set; } = 14;
    public SettingsFontWeight GlobalFontWeight { get; set; } = SettingsFontWeight.Medium;

    public string PosGrossAmountColor { get; set; } = "#FF1B5E20";
    public string PosNetAmountColor { get; set; } = "#FF1565C0";
    public string PosPaidAmountColor { get; set; } = "#FF00897B";
    public string PosRemainingAmountColor { get; set; } = "#FFE65100";
    public string PosPreviousBalanceColor { get; set; } = "#FF6A1B9A";
    public string PosGrossAmountBackground { get; set; } = "#00FFFFFF";
    public string PosNetAmountBackground { get; set; } = "#00FFFFFF";
    public string PosPaidAmountBackground { get; set; } = "#00FFFFFF";
    public string PosRemainingAmountBackground { get; set; } = "#00FFFFFF";
    public string PosPreviousBalanceBackground { get; set; } = "#00FFFFFF";

    public bool ShowProductImage { get; set; } = true;
    public bool ShowSku { get; set; } = true;
    public bool ShowBarcode { get; set; } = true;
    public bool ShowStock { get; set; } = true;
    public bool ShowCustomerBalance { get; set; } = true;
    public bool ShowPreviousBalance { get; set; } = true;
    public bool ShowQuickItems { get; set; } = true;
    public bool ShowDiscount { get; set; } = true;
    public bool ShowInvoiceNotes { get; set; } = true;

    public InvoiceTemplateOption InvoiceTemplate { get; set; } = InvoiceTemplateOption.A4;
    public string InvoicePrimaryColor { get; set; } = "#FF1A6B8A";
    public string InvoiceTextColor { get; set; } = "#FF263238";
    public string InvoiceBackgroundColor { get; set; } = "#FFFFFFFF";
    public bool ShowInvoiceLogo { get; set; } = true;
    public bool ShowInvoiceTaxId { get; set; } = true;
    public bool ShowInvoiceCommercialRegister { get; set; } = true;
    public bool ShowInvoiceFooter { get; set; } = true;
    public string CustomInvoiceFooter { get; set; } = "شكراً لتعاملكم معنا";

    public string BackupFolder { get; set; } = string.Empty;
}

/// <summary>Reads and writes application settings in the current user's local application data folder.</summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public SettingsService()
    {
        SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AlTajerPro",
            "settings.json");
    }

    /// <summary>The full path to settings.json.</summary>
    public string SettingsPath { get; }

    /// <summary>Loads saved settings, or returns defaults when no usable settings file exists.</summary>
    public ProgramSettings LoadSettings()
    {
        if (!File.Exists(SettingsPath))
            return CreateDefaultSettings();

        try
        {
            var json = File.ReadAllText(SettingsPath);
            return JsonSerializer.Deserialize<ProgramSettings>(json, SerializerOptions) ?? CreateDefaultSettings();
        }
        catch (JsonException)
        {
            return CreateDefaultSettings();
        }
        catch (IOException)
        {
            return CreateDefaultSettings();
        }
        catch (UnauthorizedAccessException)
        {
            return CreateDefaultSettings();
        }
    }

    /// <summary>Saves the supplied settings as UTF-8 JSON, creating the settings directory when needed.</summary>
    public void SaveSettings(ProgramSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var directory = Path.GetDirectoryName(SettingsPath)
            ?? throw new InvalidOperationException("The settings file does not have a parent directory.");
        Directory.CreateDirectory(directory);
        var json = JsonSerializer.Serialize(settings, SerializerOptions);
        File.WriteAllText(SettingsPath, json);
    }

    /// <summary>Creates a fresh settings instance with the built-in defaults.</summary>
    public ProgramSettings CreateDefaultSettings() => new()
    {
        StoreName = string.Empty,
        ManagerName = string.Empty,
        Phone = string.Empty,
        Address = string.Empty,
        TaxId = string.Empty,
        CommercialRegister = string.Empty,
        LogoPath = string.Empty,
        Theme = AppTheme.Default,
        ArabicFont = ArabicFontOption.Cairo,
        GlobalFontSize = 14,
        GlobalFontWeight = SettingsFontWeight.Medium,
        PosGrossAmountColor = "#FF1B5E20",
        PosNetAmountColor = "#FF1565C0",
        PosPaidAmountColor = "#FF00897B",
        PosRemainingAmountColor = "#FFE65100",
        PosPreviousBalanceColor = "#FF6A1B9A",
        PosGrossAmountBackground = "#00FFFFFF",
        PosNetAmountBackground = "#00FFFFFF",
        PosPaidAmountBackground = "#00FFFFFF",
        PosRemainingAmountBackground = "#00FFFFFF",
        PosPreviousBalanceBackground = "#00FFFFFF",
        ShowProductImage = true,
        ShowSku = true,
        ShowBarcode = true,
        ShowStock = true,
        ShowCustomerBalance = true,
        ShowPreviousBalance = true,
        ShowQuickItems = true,
        ShowDiscount = true,
        ShowInvoiceNotes = true,
        InvoiceTemplate = InvoiceTemplateOption.A4,
        InvoicePrimaryColor = "#FF1A6B8A",
        InvoiceTextColor = "#FF263238",
        InvoiceBackgroundColor = "#FFFFFFFF",
        ShowInvoiceLogo = true,
        ShowInvoiceTaxId = true,
        ShowInvoiceCommercialRegister = true,
        ShowInvoiceFooter = true,
        CustomInvoiceFooter = "شكراً لتعاملكم معنا",
        BackupFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AlTajerPro", "Backups")
    };

    /// <summary>Returns a detached copy suitable for editing without mutating the saved/current object.</summary>
    public static ProgramSettings Copy(ProgramSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return JsonSerializer.Deserialize<ProgramSettings>(JsonSerializer.Serialize(settings, SerializerOptions), SerializerOptions)
            ?? new ProgramSettings();
    }
}
