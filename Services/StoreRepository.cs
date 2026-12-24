using Dapper;
using Microsoft.Data.Sqlite;
using AlTajerPro.Data;
using AlTajerPro.Models;

namespace AlTajerPro.Services;

public sealed class StoreRepository
{
    private static readonly string[] RequiredTables =
    [
        "users", "items", "customers", "invoices", "invoice_lines",
        "installment_contracts", "installment_payments", "cash_vouchers"
    ];

    private readonly DatabaseInitializer _database;

    public string DatabasePath => _database.DatabasePath;

    public StoreRepository(string? databasePath = null) => _database = new DatabaseInitializer(databasePath);

    public Task InitializeAsync(CancellationToken cancellationToken = default) =>
        _database.InitializeAsync(cancellationToken);

    public async Task<IReadOnlyList<Item>> GetItemsAsync(string? search = null, CancellationToken cancellationToken = default)
    {
        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var rows = await connection.QueryAsync<Item>(new CommandDefinition("""
            SELECT id AS Id, sku AS Sku, name AS Name, unit AS Unit, barcode AS Barcode,
                   cost AS Cost, selling_price AS SellingPrice, dozen_price AS DozenPrice,
                   units_per_dozen AS UnitsPerDozen, stock AS Stock, reorder_level AS ReorderLevel,
                   quick_item AS QuickItem, is_active AS IsActive, created_at AS CreatedAt
            FROM items
            WHERE is_active = 1 AND (@Pattern IS NULL OR name LIKE @Pattern OR sku LIKE @Pattern OR barcode LIKE @Pattern)
            ORDER BY name;
            """, new { Pattern = pattern }, cancellationToken: cancellationToken)).ConfigureAwait(false);
        return rows.AsList();
    }

    public async Task<Item?> GetItemAsync(long id, CancellationToken cancellationToken = default)
    {
        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        return await connection.QuerySingleOrDefaultAsync<Item>(new CommandDefinition("""
            SELECT id AS Id, sku AS Sku, name AS Name, unit AS Unit, barcode AS Barcode,
                   cost AS Cost, selling_price AS SellingPrice, dozen_price AS DozenPrice,
                   units_per_dozen AS UnitsPerDozen, stock AS Stock, reorder_level AS ReorderLevel,
                   quick_item AS QuickItem, is_active AS IsActive, created_at AS CreatedAt
            FROM items WHERE id = @Id;
            """, new { Id = id }, cancellationToken: cancellationToken)).ConfigureAwait(false);
    }

    /// <summary>Inserts a new item when Id is zero, otherwise updates the matching item and returns its Id.</summary>
    public async Task<long> SaveItemAsync(Item item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (string.IsNullOrWhiteSpace(item.Name)) throw new ArgumentException("Item name is required.", nameof(item));
        if (string.IsNullOrWhiteSpace(item.Unit)) throw new ArgumentException("Item unit is required.", nameof(item));
        if (item.Cost < 0 || item.SellingPrice < 0 || item.DozenPrice < 0 || item.Stock < 0 || item.ReorderLevel < 0)
            throw new ArgumentOutOfRangeException(nameof(item), "Item prices, stock, and reorder level cannot be negative.");
        if (item.UnitsPerDozen <= 0) throw new ArgumentOutOfRangeException(nameof(item), "Units per dozen must be positive.");

        item.Barcode = string.IsNullOrWhiteSpace(item.Barcode) ? null : item.Barcode.Trim();
        item.Name = item.Name.Trim();
        item.Unit = item.Unit.Trim();
        var values = new
        {
            item.Id,
            item.Sku,
            item.Name,
            item.Unit,
            item.Barcode,
            item.Cost,
            item.SellingPrice,
            item.DozenPrice,
            item.UnitsPerDozen,
            item.Stock,
            item.ReorderLevel,
            item.QuickItem,
            item.IsActive,
            CreatedAt = item.CreatedAt == default ? DateTime.Now : item.CreatedAt
        };

        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        if (item.Id <= 0)
        {
            var id = await connection.QuerySingleAsync<long>(new CommandDefinition("""
                INSERT INTO items
                    (sku, name, unit, barcode, cost, selling_price, dozen_price, units_per_dozen,
                     stock, reorder_level, quick_item, is_active, created_at)
                VALUES
                    (@Sku, @Name, @Unit, @Barcode, @Cost, @SellingPrice, @DozenPrice, @UnitsPerDozen,
                     @Stock, @ReorderLevel, @QuickItem, @IsActive, @CreatedAt)
                RETURNING id;
                """, values, cancellationToken: cancellationToken)).ConfigureAwait(false);
            item.Id = id;
            item.CreatedAt = values.CreatedAt;
            return id;
        }

        var changed = await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE items
            SET sku = @Sku, name = @Name, unit = @Unit, barcode = @Barcode,
                cost = @Cost, selling_price = @SellingPrice, dozen_price = @DozenPrice,
                units_per_dozen = @UnitsPerDozen, stock = @Stock, reorder_level = @ReorderLevel,
                quick_item = @QuickItem, is_active = @IsActive
            WHERE id = @Id;
            """, values, cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (changed != 1) throw new KeyNotFoundException($"Item {item.Id} was not found.");
        return item.Id;
    }

    /// <summary>Returns active items whose positive reorder threshold is at or above current stock.</summary>
    public async Task<IReadOnlyList<Item>> GetShortageItemsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var rows = await connection.QueryAsync<Item>(new CommandDefinition("""
            SELECT id AS Id, sku AS Sku, name AS Name, unit AS Unit, barcode AS Barcode,
                   cost AS Cost, selling_price AS SellingPrice, dozen_price AS DozenPrice,
                   units_per_dozen AS UnitsPerDozen, stock AS Stock, reorder_level AS ReorderLevel,
                   quick_item AS QuickItem, is_active AS IsActive, created_at AS CreatedAt
            FROM items
            WHERE is_active = 1 AND reorder_level > 0 AND stock <= reorder_level
            ORDER BY (reorder_level - stock) DESC, name;
            """, cancellationToken: cancellationToken)).ConfigureAwait(false);
        return rows.AsList();
    }

    /// <summary>Returns active items flagged for quick selection.</summary>
    public async Task<IReadOnlyList<Item>> GetQuickItemsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var rows = await connection.QueryAsync<Item>(new CommandDefinition("""
            SELECT id AS Id, sku AS Sku, name AS Name, unit AS Unit, barcode AS Barcode,
                   cost AS Cost, selling_price AS SellingPrice, dozen_price AS DozenPrice,
                   units_per_dozen AS UnitsPerDozen, stock AS Stock, reorder_level AS ReorderLevel,
                   quick_item AS QuickItem, is_active AS IsActive, created_at AS CreatedAt
            FROM items WHERE is_active = 1 AND quick_item = 1
            ORDER BY name;
            """, cancellationToken: cancellationToken)).ConfigureAwait(false);
        return rows.AsList();
    }

    /// <summary>Checks whether a nonblank barcode is already assigned, optionally excluding one item Id.</summary>
    public async Task<bool> BarcodeExistsAsync(string barcode, long? excludeItemId = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode)) return false;
        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var count = await connection.ExecuteScalarAsync<long>(new CommandDefinition("""
            SELECT COUNT(*) FROM items
            WHERE barcode = @Barcode AND (@ExcludeItemId IS NULL OR id <> @ExcludeItemId);
            """, new { Barcode = barcode.Trim(), ExcludeItemId = excludeItemId },
            cancellationToken: cancellationToken)).ConfigureAwait(false);
        return count > 0;
    }

    public async Task<IReadOnlyList<Customer>> GetCustomersAsync(string? search = null, CancellationToken cancellationToken = default)
    {
        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var rows = await connection.QueryAsync<Customer>(new CommandDefinition("""
            SELECT id AS Id, name AS Name, phone AS Phone, email AS Email, address AS Address,
                   balance AS Balance, created_at AS CreatedAt
            FROM customers
            WHERE @Pattern IS NULL OR name LIKE @Pattern OR phone LIKE @Pattern
            ORDER BY name;
            """, new { Pattern = pattern }, cancellationToken: cancellationToken)).ConfigureAwait(false);
        return rows.AsList();
    }

    public async Task<Customer?> GetCustomerAsync(long id, CancellationToken cancellationToken = default)
    {
        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        return await connection.QuerySingleOrDefaultAsync<Customer>(new CommandDefinition("""
            SELECT id AS Id, name AS Name, phone AS Phone, email AS Email, address AS Address,
                   balance AS Balance, created_at AS CreatedAt
            FROM customers WHERE id = @Id;
            """, new { Id = id }, cancellationToken: cancellationToken)).ConfigureAwait(false);
    }

    public async Task<long> SaveCustomerAsync(Customer customer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(customer);
        if (string.IsNullOrWhiteSpace(customer.Name))
            throw new ArgumentException("Customer name is required.", nameof(customer));
        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var id = await connection.QuerySingleAsync<long>(new CommandDefinition("""
            INSERT INTO customers (name, phone, email, address, balance, created_at)
            VALUES (@Name, @Phone, @Email, @Address, @Balance, @CreatedAt)
            RETURNING id;
            """, new
            {
                Name = customer.Name.Trim(),
                customer.Phone,
                customer.Email,
                customer.Address,
                customer.Balance,
                CreatedAt = customer.CreatedAt == default ? DateTime.Now : customer.CreatedAt
            }, cancellationToken: cancellationToken)).ConfigureAwait(false);
        customer.Id = id;
        return id;
    }

    /// <summary>Creates an invoice, deducts unit-converted stock, and applies payment/balance updates atomically.</summary>
    public async Task<long> CreateInvoiceAsync(CreateInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.InvoiceNumber))
            throw new ArgumentException("Invoice number is required.", nameof(request));
        if (request.Lines is null || request.Lines.Count == 0)
            throw new ArgumentException("An invoice must contain at least one line.", nameof(request));
        if (request.PaidAmount < 0 || string.IsNullOrWhiteSpace(request.PaymentMethod))
            throw new ArgumentException("Payment amount and method are invalid.", nameof(request));
        if (request.Lines.Any(line => line.ItemId <= 0 || line.Quantity <= 0 || line.UnitPrice < 0 || line.Discount < 0 || line.UnitMultiplier <= 0))
            throw new ArgumentException("Invoice lines require a valid item, positive quantity and conversion, and non-negative prices/discounts.", nameof(request));

        await using var connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var lineData = new List<(InvoiceLineDraft Draft, string Name, decimal Total)>(request.Lines.Count);
            decimal subtotal = 0m;
            foreach (var line in request.Lines)
            {
                var stockQuantity = line.Quantity * line.UnitMultiplier;
                var gross = decimal.Round(line.Quantity * line.UnitPrice, 2, MidpointRounding.AwayFromZero);
                if (line.Discount > gross)
                    throw new ArgumentException("A line discount cannot exceed its gross amount.", nameof(request));

                var changed = await connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE items SET stock = stock - @StockQuantity
                    WHERE id = @ItemId AND is_active = 1 AND stock >= @StockQuantity;
                    """, new { line.ItemId, StockQuantity = stockQuantity }, transaction,
                    cancellationToken: cancellationToken)).ConfigureAwait(false);
                if (changed != 1)
                    throw new InvalidOperationException($"Item {line.ItemId} is unavailable or has insufficient stock.");

                var itemName = await connection.QuerySingleAsync<string>(new CommandDefinition(
                    "SELECT name FROM items WHERE id = @ItemId;", new { line.ItemId }, transaction,
                    cancellationToken: cancellationToken)).ConfigureAwait(false);
                var total = gross - line.Discount;
                subtotal += total;
                lineData.Add((line, itemName, total));
            }

            var retainedPayment = Math.Min(request.PaidAmount, subtotal);
            var overpayment = Math.Max(0m, request.PaidAmount - subtotal);
            var invoiceId = await connection.QuerySingleAsync<long>(new CommandDefinition("""
                INSERT INTO invoices
                    (invoice_number, customer_id, user_id, invoice_date, subtotal, total, paid_amount, payment_method, overpayment_disposition, notes)
                VALUES
                    (@InvoiceNumber, @CustomerId, @UserId, @InvoiceDate, @Subtotal, @Total, @PaidAmount, @PaymentMethod, @OverpaymentDisposition, @Notes)
                RETURNING id;
                """, new
                {
                    request.InvoiceNumber,
                    request.CustomerId,
                    request.UserId,
                    request.InvoiceDate,
                    Subtotal = subtotal,
                    Total = subtotal,
                    PaidAmount = retainedPayment,
                    request.PaymentMethod,
                    request.OverpaymentDisposition,
                    request.Notes
                }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

            foreach (var (draft, name, total) in lineData)
            {
                await connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO invoice_lines
                        (invoice_id, item_id, item_name, quantity, unit_price, discount, unit, unit_multiplier, line_total)
                    VALUES
                        (@InvoiceId, @ItemId, @ItemName, @Quantity, @UnitPrice, @Discount, @Unit, @UnitMultiplier, @LineTotal);
                    """, new
                    {
                        InvoiceId = invoiceId,
                        draft.ItemId,
                        ItemName = name,
                        draft.Quantity,
                        draft.UnitPrice,
                        draft.Discount,
                        draft.Unit,
                        draft.UnitMultiplier,
                        LineTotal = total
                    }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
            }

            if (retainedPayment > 0)
            {
                await connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO cash_vouchers (voucher_number, voucher_type, customer_id, invoice_id, user_id, amount, voucher_date, description)
                    VALUES (@VoucherNumber, 'Receipt', @CustomerId, @InvoiceId, @UserId, @Amount, @VoucherDate, @Description);
                    """, new
                    {
                        VoucherNumber = $"RCV-{request.InvoiceNumber}",
                        request.CustomerId,
                        InvoiceId = invoiceId,
                        request.UserId,
                        Amount = retainedPayment,
                        VoucherDate = request.InvoiceDate,
                        Description = $"تحصيل فاتورة {request.InvoiceNumber}"
                    }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
            }

            if (request.CustomerId is long customerId)
            {
                var balanceDelta = subtotal - retainedPayment;
                if (overpayment > 0 && request.OverpaymentDisposition is "خصم من الحساب السابق" or "إضافة رصيد دائن")
                    balanceDelta -= overpayment;
                await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE customers SET balance = balance + @Delta WHERE id = @CustomerId;",
                    new { Delta = balanceDelta, CustomerId = customerId }, transaction,
                    cancellationToken: cancellationToken)).ConfigureAwait(false);
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return invoiceId;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    public async Task BackupDatabaseAsync(string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);
        var destination = Path.GetFullPath(destinationPath);
        if (string.Equals(destination, DatabasePath, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Backup destination must differ from the active database.", nameof(destinationPath));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

        await using var source = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await ValidateDatabaseAsync(source, cancellationToken).ConfigureAwait(false);
        var targetString = new SqliteConnectionStringBuilder
        {
            DataSource = destination,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        }.ToString();
        await using var target = new SqliteConnection(targetString);
        await target.OpenAsync(cancellationToken).ConfigureAwait(false);
        source.BackupDatabase(target);
    }

    /// <summary>Restores only a readable SQLite backup with the expected tables and no FK violations.</summary>
    public async Task RestoreDatabaseAsync(string backupPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        var sourcePath = Path.GetFullPath(backupPath);
        if (string.Equals(sourcePath, DatabasePath, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Restore source must differ from the active database.", nameof(backupPath));
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("Backup file was not found.", sourcePath);

        await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);
        var sourceString = new SqliteConnectionStringBuilder
        {
            DataSource = sourcePath,
            Mode = SqliteOpenMode.ReadOnly,
            ForeignKeys = true
        }.ToString();
        await using var source = new SqliteConnection(sourceString);
        await source.OpenAsync(cancellationToken).ConfigureAwait(false);
        await ValidateDatabaseAsync(source, cancellationToken).ConfigureAwait(false);

        await using var target = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        source.BackupDatabase(target);
    }

    private static async Task ValidateDatabaseAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        var integrity = await connection.ExecuteScalarAsync<string>(new CommandDefinition(
            "PRAGMA quick_check;", cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Database integrity check failed.");

        var tableCount = await connection.ExecuteScalarAsync<long>(new CommandDefinition("""
            SELECT COUNT(*) FROM sqlite_master
            WHERE type = 'table' AND name IN
                ('users', 'items', 'customers', 'invoices', 'invoice_lines',
                 'installment_contracts', 'installment_payments', 'cash_vouchers');
            """, cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (tableCount != RequiredTables.Length)
            throw new InvalidDataException("The database does not contain the expected AlTajerPro schema.");

        var foreignKeyViolation = await connection.ExecuteScalarAsync<string>(new CommandDefinition(
            "PRAGMA foreign_key_check;", cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (foreignKeyViolation is not null)
            throw new InvalidDataException("Database contains foreign-key violations.");
    }
}
