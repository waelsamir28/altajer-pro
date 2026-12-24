using Dapper;
using Microsoft.Data.Sqlite;
using AlTajerPro.Models;

namespace AlTajerPro.Services;

/// <summary>Provides the initial Egyptian retail assortment for a new, empty item catalogue.</summary>
public static class SeedData
{
    private sealed record SeedItem(
        string Barcode, string Sku, string Name, string Unit,
        decimal Cost, decimal SellingPrice, decimal DozenPrice,
        decimal Stock, decimal ReorderLevel, bool QuickItem);

    private static readonly SeedItem[] Items =
    [
        new("6221000000001", "SEED-001", "كراسة ٦٠ ورقة سلك", "كراسة", 18m, 25m, 270m, 45m, 10m, true),
        new("6221000000002", "SEED-002", "كراسة ١٠٠ ورقة مسطرة", "كراسة", 22m, 30m, 324m, 38m, 10m, true),
        new("6221000000003", "SEED-003", "كراسة مربعات ٤٠ ورقة", "كراسة", 12m, 17m, 180m, 52m, 12m, true),
        new("6221000000004", "SEED-004", "دفتر رسم ٢٠ ورقة", "دفتر", 16m, 23m, 248m, 24m, 6m, false),
        new("6221000000005", "SEED-005", "ورق تصوير أبيض A4", "رزمة", 155m, 185m, 1998m, 18m, 5m, true),
        new("6221000000006", "SEED-006", "ورق ملون A4", "رزمة", 72m, 95m, 1026m, 16m, 4m, false),
        new("6221000000007", "SEED-007", "قلم جاف أزرق", "قلم", 3m, 5m, 54m, 120m, 30m, true),
        new("6221000000008", "SEED-008", "قلم جاف أسود", "قلم", 3m, 5m, 54m, 96m, 24m, true),
        new("6221000000009", "SEED-009", "قلم جاف أحمر", "قلم", 3m, 5m, 54m, 72m, 18m, true),
        new("6221000000010", "SEED-010", "قلم رصاص HB", "قلم", 4m, 6m, 66m, 84m, 20m, true),
        new("6221000000011", "SEED-011", "قلم رصاص سنون ٠٫٥ مم", "قلم", 10m, 15m, 162m, 30m, 8m, false),
        new("6221000000012", "SEED-012", "سنون رصاص ٠٫٥ مم", "علبة", 8m, 12m, 130m, 22m, 6m, false),
        new("6221000000013", "SEED-013", "قلم فلوماستر أسود", "قلم", 12m, 18m, 194m, 20m, 5m, false),
        new("6221000000014", "SEED-014", "قلم تحديد فسفوري أصفر", "قلم", 14m, 22m, 238m, 18m, 5m, false),
        new("6221000000015", "SEED-015", "ألوان خشب ١٢ لون", "علبة", 48m, 65m, 702m, 15m, 4m, true),
        new("6221000000016", "SEED-016", "ألوان شمع ١٢ لون", "علبة", 32m, 45m, 486m, 19m, 5m, false),
        new("6221000000017", "SEED-017", "ألوان مائية ١٢ لون", "علبة", 55m, 75m, 810m, 12m, 3m, false),
        new("6221000000018", "SEED-018", "مسطرة بلاستيك ٢٠ سم", "قطعة", 4m, 7m, 76m, 36m, 10m, true),
        new("6221000000019", "SEED-019", "مسطرة بلاستيك ٣٠ سم", "قطعة", 7m, 11m, 119m, 25m, 7m, false),
        new("6221000000020", "SEED-020", "ممحاة بيضاء", "قطعة", 2m, 4m, 43m, 60m, 15m, true),
        new("6221000000021", "SEED-021", "براية معدن بفتحة واحدة", "قطعة", 5m, 8m, 86m, 28m, 8m, true),
        new("6221000000022", "SEED-022", "لاصق عصا ٢١ جم", "قطعة", 12m, 18m, 194m, 20m, 5m, false),
        new("6221000000023", "SEED-023", "غراء أبيض ٥٠ مل", "عبوة", 10m, 16m, 173m, 18m, 5m, false),
        new("6221000000024", "SEED-024", "مقص مدرسي صغير", "قطعة", 18m, 28m, 302m, 14m, 4m, false),
        new("6221000000025", "SEED-025", "دباسة مكتبية صغيرة", "قطعة", 68m, 95m, 1026m, 8m, 2m, false),
        new("6221000000026", "SEED-026", "دبابيس دباسة رقم ١٠", "علبة", 9m, 14m, 151m, 26m, 7m, false),
        new("6221000000027", "SEED-027", "مشابك ورق صغيرة", "علبة", 8m, 13m, 140m, 22m, 6m, false),
        new("6221000000028", "SEED-028", "مشابك ورق كبيرة", "علبة", 12m, 18m, 194m, 15m, 4m, false),
        new("6221000000029", "SEED-029", "ملف بلاستيك كبسونة", "قطعة", 6m, 10m, 108m, 40m, 10m, true),
        new("6221000000030", "SEED-030", "حافظة مستندات كبسولة", "قطعة", 22m, 32m, 346m, 14m, 4m, false),
        new("6221000000031", "SEED-031", "ظرف ورقي أبيض A4", "قطعة", 2m, 4m, 43m, 80m, 20m, false),
        new("6221000000032", "SEED-032", "شريط لاصق شفاف صغير", "بكرة", 7m, 11m, 119m, 25m, 7m, true),
        new("6221000000033", "SEED-033", "شريط لاصق عريض", "بكرة", 18m, 27m, 292m, 13m, 4m, false),
        new("6221000000034", "SEED-034", "آلة حاسبة مكتبية صغيرة", "قطعة", 95m, 135m, 1458m, 7m, 2m, false),
        new("6221000000035", "SEED-035", "دفتر إيصالات صغير", "دفتر", 15m, 22m, 238m, 14m, 4m, false),
        new("6221000000036", "SEED-036", "قماش خياطة قطني نصف متر", "قطعة", 28m, 40m, 432m, 11m, 3m, false),
        new("6221000000037", "SEED-037", "خيط خياطة أبيض", "بكرة", 8m, 13m, 140m, 25m, 7m, true),
        new("6221000000038", "SEED-038", "خيط خياطة أسود", "بكرة", 8m, 13m, 140m, 20m, 6m, true),
        new("6221000000039", "SEED-039", "خيط تطريز ملون", "بكرة", 6m, 10m, 108m, 32m, 8m, false),
        new("6221000000040", "SEED-040", "إبرة خياطة يدوية", "علبة", 12m, 20m, 216m, 12m, 3m, false),
        new("6221000000041", "SEED-041", "أزرار بلاستيك متنوعة", "كيس", 10m, 16m, 173m, 16m, 4m, false),
        new("6221000000042", "SEED-042", "سوستة ملابس ٢٠ سم", "قطعة", 5m, 9m, 97m, 30m, 8m, false),
        new("6221000000043", "SEED-043", "شريط ساتان عرض ٢ سم", "متر", 4m, 7m, 76m, 42m, 10m, false),
        new("6221000000044", "SEED-044", "بالونة ألوان", "قطعة", 2m, 4m, 43m, 72m, 18m, true),
        new("6221000000045", "SEED-045", "كرة مطاطية صغيرة", "قطعة", 18m, 28m, 302m, 18m, 5m, false),
        new("6221000000046", "SEED-046", "سيارة لعبة بلاستيك", "قطعة", 25m, 38m, 410m, 12m, 3m, false),
        new("6221000000047", "SEED-047", "دمية صغيرة", "قطعة", 42m, 60m, 648m, 8m, 2m, false),
        new("6221000000048", "SEED-048", "مكعبات تركيب صغيرة", "علبة", 75m, 105m, 1134m, 6m, 2m, false),
        new("6221000000049", "SEED-049", "صفارة أطفال بلاستيك", "قطعة", 7m, 12m, 130m, 21m, 6m, false),
        new("6221000000050", "SEED-050", "طقم صلصال ٦ ألوان", "علبة", 38m, 55m, 594m, 10m, 3m, false)
    ];

    /// <summary>Inserts the 50-item starter catalogue atomically, and only if no items exist.</summary>
    public static async Task SeedItemsIfEmptyAsync(SqliteConnection connection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var count = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
                "SELECT COUNT(*) FROM items;", transaction: transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
            if (count == 0)
            {
                if (Items.Length != 50)
                    throw new InvalidOperationException("The starter catalogue must contain exactly 50 items.");

                const string insertSql = """
                    INSERT INTO items
                        (sku, name, unit, barcode, cost, selling_price, dozen_price, units_per_dozen,
                         stock, reorder_level, quick_item, is_active)
                    VALUES
                        (@Sku, @Name, @Unit, @Barcode, @Cost, @SellingPrice, @DozenPrice, 12,
                         @Stock, @ReorderLevel, @QuickItem, 1);
                    """;
                for (var index = 0; index < Items.Length; index++)
                {
                    var item = Items[index];
                    await connection.ExecuteAsync(new CommandDefinition(insertSql, new
                    {
                        item.Sku,
                        item.Name,
                        item.Unit,
                        Barcode = CreateSeedEan13(index + 1),
                        item.Cost,
                        item.SellingPrice,
                        item.DozenPrice,
                        item.Stock,
                        item.ReorderLevel,
                        item.QuickItem
                    }, transaction: transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
                }
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private static string CreateSeedEan13(int sequence)
    {
        var body = $"622{sequence:000000000}";
        var sum = 0;
        for (var index = 0; index < body.Length; index++)
            sum += (body[index] - '0') * (index % 2 == 0 ? 1 : 3);
        return body + ((10 - sum % 10) % 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
