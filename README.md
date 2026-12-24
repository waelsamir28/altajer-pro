# AL-TAJER PRO | التاجر برو

A Windows 10/11 desktop application built with .NET 8 WPF, SQLite, and Dapper. The interface is Arabic RTL and includes a local product catalogue, point-of-sale invoice workflow, item and customer editors, appearance/settings controls, offline activation prototype, and local data protection utilities.

## Implemented in this project

- SQLite schema initialization and additive migrations for item barcodes, piece/dozen pricing, stock thresholds, invoice payments, unit conversion, and discounts.
- A first-run catalogue of exactly 50 Arabic retail items, inserted only when the item table is empty. Seed barcodes are generated as unique, checksum-valid EAN-13 values.
- Item creation/editing with input validation, automatically generated EAN-13 barcodes, printable barcode preview, unique-barcode checks, stock thresholds, quick-item flags, and piece/dozen prices.
- POS item autocomplete, barcode lookup, quick-item buttons, F2 floating item picker, unit-selection dialog, Space-key unit toggle, payment method/amount entry, overpayment handling, shortage count/report, and invoice printing using the selected print format and store settings.
- Transactional invoice persistence that converts sold units into base stock units, checks available stock, stores line discounts/payment metadata, records retained receipts, and updates linked customer balances. A customer editor supports contact details and an opening balance.
- Four local settings tabs for store identity/logo, themes/fonts/font weight, POS amount colors and visibility, invoice layout/fields, and backup folder selection. Appearance previews are applied live and restored when settings are closed without saving.
- Timestamped SQLite backups on application exit with automatic retention of the newest 30 backup files, plus the five-second animated startup splash.
- A local trial/activation prototype and standalone HTML key generator; see the security caveat below.

## Build and run on Windows

Install the .NET 8 SDK and run:

```powershell
dotnet restore .\AlTajerPro.csproj
dotnet run --project .\AlTajerPro.csproj
```

To publish a self-contained Windows x64 single-file executable:

```powershell
dotnet publish .\AlTajerPro.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishReadyToRun=true -o .\publish
```

The GitHub Actions workflow at `.github/workflows/build-windows-exe.yml` builds and publishes the Windows executable as an artifact. This project was reviewed in a Linux sandbox where the .NET SDK and WPF runtime are unavailable, so a Windows CI or local Windows build is still required before release.

## Local data and backups

The database is stored at `%LOCALAPPDATA%\AlTajerPro\Data\AlTajerPro.db`. Settings are stored at `%LOCALAPPDATA%\AlTajerPro\settings.json`. Backups default to `%LOCALAPPDATA%\AlTajerPro\Backups`, or to the configured folder, and the newest 30 files are retained.

Arabic font choices use installed system fonts with normal Windows fallbacks. No font files are bundled; confirm licensing and redistribution rights before shipping any font asset.

## Licensing and release cautions

The desktop client and standalone key generator share a secret. A determined user can extract it and generate keys, so this offline mechanism is a lightweight demonstration/deterrent, not tamper-proof commercial licensing. The machine code hashes Windows `MachineGuid` and the computer name; it does not read CPU or motherboard serial numbers. The local trial/license record uses DPAPI as best-effort concealment, but local administrators can alter state or patch the client. For meaningful license security, keep signing keys off-client and verify asymmetric signatures, or use a licensing service when connectivity is available.

This is not yet a production-certified ERP. Before commercial deployment, complete Windows build and acceptance testing, review accounting/tax policy, verify printer behavior and device-specific barcode output, and implement remaining purchase, installment collection, user/role, restore-management, and deployment/signing workflows. Confirm backups and restore procedures using copies of real data before relying on them operationally.
