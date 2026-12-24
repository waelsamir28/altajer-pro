using Microsoft.Data.Sqlite;
using AlTajerPro.Services;

namespace AlTajerPro.Data;

public sealed class DatabaseInitializer
{
    private readonly SemaphoreSlim _initializationGate = new(1, 1);
    private bool _initialized;

    public string DatabasePath { get; }
    public string ConnectionString { get; }

    public DatabaseInitializer(string? databasePath = null)
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var defaultDatabasePath = Path.Combine(localAppData, "AlTajerPro", "Data", "AlTajerPro.db");
        DatabasePath = Path.GetFullPath(databasePath ?? defaultDatabasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            DefaultTimeout = 30
        }.ToString();
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized) return;
        await _initializationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_initialized) return;

            // Self-heal before trusting any existing database: if the file is
            // corrupt we quarantine it so a fresh, valid database is created below.
            await EnsureDatabaseIsHealthyAsync(cancellationToken).ConfigureAwait(false);

            await using var connection = new SqliteConnection(ConnectionString);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using (var wal = connection.CreateCommand())
            {
                wal.CommandText = "PRAGMA journal_mode=WAL;";
                await wal.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            await using var schema = connection.CreateCommand();
            schema.CommandText = Schema;
            await schema.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await MigrateItemColumnsAsync(connection, cancellationToken).ConfigureAwait(false);
            await MigrateInvoiceColumnsAsync(connection, cancellationToken).ConfigureAwait(false);
            await using (var barcodeIndex = connection.CreateCommand())
            {
                barcodeIndex.CommandText = """
                    UPDATE items SET barcode = trim(barcode) WHERE barcode IS NOT NULL AND trim(barcode) <> '';
                    UPDATE items SET barcode = NULL
                    WHERE barcode IS NOT NULL AND trim(barcode) <> ''
                      AND id NOT IN (SELECT MIN(id) FROM items WHERE barcode IS NOT NULL AND trim(barcode) <> '' GROUP BY barcode COLLATE NOCASE);
                    CREATE UNIQUE INDEX IF NOT EXISTS ux_items_barcode_nonempty
                    ON items(barcode COLLATE NOCASE) WHERE barcode IS NOT NULL AND trim(barcode) <> '';
                    """;
                await barcodeIndex.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            await SeedData.SeedItemsIfEmptyAsync(connection, cancellationToken).ConfigureAwait(false);
            _initialized = true;
        }
        finally
        {
            _initializationGate.Release();
        }
    }

    public async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken).ConfigureAwait(false);
        var connection = new SqliteConnection(ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Verifies a pre-existing database is readable and internally consistent. When the
    /// file exists but fails an integrity check it is moved aside (quarantined) so the
    /// initialization below creates a clean database. This gives the app a self-repair
    /// path on launch without user intervention.
    /// </summary>
    private async Task EnsureDatabaseIsHealthyAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(DatabasePath))
            return; // Nothing to validate; the schema step will create it.

        var healthConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadOnly,
            ForeignKeys = false
        }.ToString();

        bool healthy;
        try
        {
            await using var connection = new SqliteConnection(healthConnectionString);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA integrity_check(1);";
            var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            healthy = string.Equals(result as string, "ok", StringComparison.OrdinalIgnoreCase);
        }
        catch (SqliteException)
        {
            healthy = false;
        }
        catch (IOException)
        {
            healthy = false;
        }

        if (healthy)
            return;

        QuarantineCorruptDatabase();
    }

    /// <summary>
    /// Moves a corrupt database and its write-ahead sidecars to a timestamped
    /// ".corrupt" file so the original path becomes reusable for a fresh database.
    /// The quarantined file is kept for manual recovery.
    /// </summary>
    private void QuarantineCorruptDatabase()
    {
        try
        {
            var directory = Path.GetDirectoryName(DatabasePath)!;
            var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
            var baseName = Path.GetFileNameWithoutExtension(DatabasePath);
            var extension = Path.GetExtension(DatabasePath);
            foreach (var sidecar in new[] { DatabasePath, DatabasePath + "-wal", DatabasePath + "-shm" })
            {
                if (!File.Exists(sidecar))
                    continue;
                var target = sidecar == DatabasePath
                    ? Path.Combine(directory, $"{baseName}.corrupt.{stamp}{extension}")
                    : sidecar + $".corrupt.{stamp}";
                File.Move(sidecar, target, overwrite: true);
            }
        }
        catch
        {
            // If quarantine fails we still proceed; the open below will surface a clear error.
        }
    }

    private static async Task MigrateItemColumnsAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var inspect = connection.CreateCommand())
        {
            inspect.CommandText = "PRAGMA table_info(items);";
            await using var reader = await inspect.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                columns.Add(reader.GetString(1));
        }

        var additions = new (string Name, string Definition)[]
        {
            ("barcode", "TEXT"),
            ("dozen_price", "NUMERIC NOT NULL DEFAULT 0"),
            ("units_per_dozen", "INTEGER NOT NULL DEFAULT 12"),
            ("reorder_level", "NUMERIC NOT NULL DEFAULT 0"),
            ("quick_item", "INTEGER NOT NULL DEFAULT 0")
        };
        foreach (var (name, definition) in additions)
        {
            if (columns.Contains(name)) continue;
            await using var alter = connection.CreateCommand();
            alter.CommandText = $"ALTER TABLE items ADD COLUMN {name} {definition};";
            await alter.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task MigrateInvoiceColumnsAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await AddMissingColumnsAsync(connection, "invoices", new[]
        {
            ("paid_amount", "NUMERIC NOT NULL DEFAULT 0"),
            ("payment_method", "TEXT NOT NULL DEFAULT 'نقدي'"),
            ("overpayment_disposition", "TEXT")
        }, cancellationToken).ConfigureAwait(false);
        await AddMissingColumnsAsync(connection, "invoice_lines", new[]
        {
            ("discount", "NUMERIC NOT NULL DEFAULT 0"),
            ("unit", "TEXT NOT NULL DEFAULT 'قطعة'"),
            ("unit_multiplier", "INTEGER NOT NULL DEFAULT 1")
        }, cancellationToken).ConfigureAwait(false);
    }

    private static async Task AddMissingColumnsAsync(SqliteConnection connection, string table, (string Name, string Definition)[] additions, CancellationToken cancellationToken)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var inspect = connection.CreateCommand())
        {
            inspect.CommandText = $"PRAGMA table_info({table});";
            await using var reader = await inspect.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                columns.Add(reader.GetString(1));
        }
        foreach (var (name, definition) in additions)
        {
            if (columns.Contains(name)) continue;
            await using var alter = connection.CreateCommand();
            alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {name} {definition};";
            await alter.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS users (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            username TEXT NOT NULL UNIQUE,
            password_hash TEXT NOT NULL,
            display_name TEXT NOT NULL,
            is_active INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1)),
            created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
        );

        CREATE TABLE IF NOT EXISTS items (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            sku TEXT UNIQUE,
            name TEXT NOT NULL,
            unit TEXT NOT NULL DEFAULT 'unit',
            barcode TEXT,
            cost NUMERIC NOT NULL DEFAULT 0 CHECK (cost >= 0),
            selling_price NUMERIC NOT NULL DEFAULT 0 CHECK (selling_price >= 0),
            dozen_price NUMERIC NOT NULL DEFAULT 0 CHECK (dozen_price >= 0),
            units_per_dozen INTEGER NOT NULL DEFAULT 12 CHECK (units_per_dozen > 0),
            stock NUMERIC NOT NULL DEFAULT 0 CHECK (stock >= 0),
            reorder_level NUMERIC NOT NULL DEFAULT 0 CHECK (reorder_level >= 0),
            quick_item INTEGER NOT NULL DEFAULT 0 CHECK (quick_item IN (0, 1)),
            is_active INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1)),
            created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
        );
        CREATE INDEX IF NOT EXISTS ix_items_name ON items(name);

        CREATE TABLE IF NOT EXISTS customers (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT NOT NULL,
            phone TEXT,
            email TEXT,
            address TEXT,
            balance NUMERIC NOT NULL DEFAULT 0,
            created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
        );
        CREATE INDEX IF NOT EXISTS ix_customers_name ON customers(name);

        CREATE TABLE IF NOT EXISTS invoices (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            invoice_number TEXT NOT NULL UNIQUE,
            customer_id INTEGER REFERENCES customers(id) ON DELETE SET NULL,
            user_id INTEGER REFERENCES users(id) ON DELETE SET NULL,
            invoice_date TEXT NOT NULL,
            subtotal NUMERIC NOT NULL CHECK (subtotal >= 0),
            total NUMERIC NOT NULL CHECK (total >= 0),
            paid_amount NUMERIC NOT NULL DEFAULT 0,
            payment_method TEXT NOT NULL DEFAULT 'نقدي',
            overpayment_disposition TEXT,
            notes TEXT
        );
        CREATE INDEX IF NOT EXISTS ix_invoices_customer ON invoices(customer_id);

        CREATE TABLE IF NOT EXISTS invoice_lines (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            invoice_id INTEGER NOT NULL REFERENCES invoices(id) ON DELETE CASCADE,
            item_id INTEGER NOT NULL REFERENCES items(id) ON DELETE RESTRICT,
            item_name TEXT NOT NULL,
            quantity NUMERIC NOT NULL CHECK (quantity > 0),
            unit_price NUMERIC NOT NULL CHECK (unit_price >= 0),
            discount NUMERIC NOT NULL DEFAULT 0 CHECK (discount >= 0),
            unit TEXT NOT NULL DEFAULT 'قطعة',
            unit_multiplier INTEGER NOT NULL DEFAULT 1 CHECK (unit_multiplier > 0),
            line_total NUMERIC NOT NULL CHECK (line_total >= 0)
        );
        CREATE INDEX IF NOT EXISTS ix_invoice_lines_invoice ON invoice_lines(invoice_id);

        CREATE TABLE IF NOT EXISTS installment_contracts (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            contract_number TEXT NOT NULL UNIQUE,
            invoice_id INTEGER NOT NULL UNIQUE REFERENCES invoices(id) ON DELETE RESTRICT,
            customer_id INTEGER REFERENCES customers(id) ON DELETE SET NULL,
            total_amount NUMERIC NOT NULL CHECK (total_amount >= 0),
            down_payment NUMERIC NOT NULL DEFAULT 0 CHECK (down_payment >= 0),
            installment_count INTEGER NOT NULL CHECK (installment_count > 0),
            start_date TEXT NOT NULL,
            status TEXT NOT NULL DEFAULT 'Active'
        );

        CREATE TABLE IF NOT EXISTS installment_payments (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            contract_id INTEGER NOT NULL REFERENCES installment_contracts(id) ON DELETE CASCADE,
            due_date TEXT NOT NULL,
            amount NUMERIC NOT NULL CHECK (amount >= 0),
            paid_amount NUMERIC NOT NULL DEFAULT 0 CHECK (paid_amount >= 0),
            paid_at TEXT,
            status TEXT NOT NULL DEFAULT 'Due'
        );
        CREATE INDEX IF NOT EXISTS ix_installment_payments_contract ON installment_payments(contract_id);

        CREATE TABLE IF NOT EXISTS cash_vouchers (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            voucher_number TEXT NOT NULL UNIQUE,
            voucher_type TEXT NOT NULL CHECK (voucher_type IN ('Receipt', 'Payment')),
            customer_id INTEGER REFERENCES customers(id) ON DELETE SET NULL,
            invoice_id INTEGER REFERENCES invoices(id) ON DELETE SET NULL,
            user_id INTEGER REFERENCES users(id) ON DELETE SET NULL,
            amount NUMERIC NOT NULL CHECK (amount > 0),
            voucher_date TEXT NOT NULL,
            description TEXT
        );
        """;
}
