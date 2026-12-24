using System.Globalization;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace AlTajerPro;

/// <summary>Current local licensing state.</summary>
public enum LicenseState
{
    Trial,
    Lifetime,
    OneYear,
    Expired,
    Invalid
}

/// <summary>A snapshot of the local license state.</summary>
public sealed record LicenseStatusInfo(
    LicenseState State,
    string MachineCode,
    DateTime? ExpiresUtc,
    int? TrialDaysRemaining,
    string Message);

/// <summary>
/// Provides machine-code, local-trial, and offline activation-key checks.
///
/// SECURITY WARNING: The activation secret is necessarily present in both this client and
/// the standalone key generator. A determined user can extract it, patch this application,
/// alter local state, or reset the trial. HMAC and DPAPI only provide consistency/obfuscation;
/// this is not tamper-proof licensing or a substitute for server-side authorization.
/// </summary>
public sealed class LicensingService
{
    private const string ActivationSalt = "ALTAJER_PRO_WAEL_2026";
    private const int TrialLengthDays = 15;
    private const string ProductTag = "ALTAJERPRO|1";
    private readonly string _storageDirectory;
    private readonly string _machineCode;

    public LicensingService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
            throw new InvalidOperationException("The current user's local application-data directory is unavailable.");

        _storageDirectory = Path.Combine(appData, "AlTajerPro", "Licensing");
        _machineCode = CreateMachineCode();
    }

    /// <summary>Gets the readable machine-bound code in xxxx-xxxx-xxxx-xxxx form.</summary>
    public string GetMachineCode() => _machineCode;

    /// <summary>Returns the current license or trial state, updating the protected trial's last-seen time.</summary>
    public LicenseStatusInfo GetStatus()
    {
        try
        {
            var licensePath = Path.Combine(_storageDirectory, "license.dat");
            if (File.Exists(licensePath))
                return ReadAndValidateLicense(licensePath);

            var trialPath = Path.Combine(_storageDirectory, "trial.dat");
            var now = DateTime.UtcNow;
            DateTime started;
            DateTime lastSeen;

            if (!File.Exists(trialPath))
            {
                started = lastSeen = now;
                SaveProtected(trialPath, FormatTrialRecord(started, lastSeen));
            }
            else
            {
                var fields = ReadProtected(trialPath).Split('|');
                if (fields.Length != 5 || fields[0] != "TRIAL" || fields[1] != "1" || fields[2] != _machineCode ||
                    !long.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out var startTicks) ||
                    !long.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out var seenTicks) ||
                    !IsValidUtcTicks(startTicks) || !IsValidUtcTicks(seenTicks))
                    return InvalidStatus("The protected trial record is unreadable or does not match this computer.");

                started = new DateTime(startTicks, DateTimeKind.Utc);
                lastSeen = new DateTime(seenTicks, DateTimeKind.Utc);
                // A small tolerance avoids false alarms from minor clock adjustments. This is only a local check.
                if (now.AddMinutes(5) < lastSeen || started > now.AddMinutes(5) || lastSeen < started)
                    return InvalidStatus("The system clock appears to have moved backwards; trial status cannot be verified.");

                if (now > lastSeen)
                    SaveProtected(trialPath, FormatTrialRecord(started, now));
            }

            var end = started.AddDays(TrialLengthDays);
            if (now >= end)
                return new LicenseStatusInfo(LicenseState.Expired, _machineCode, end, 0, "The 15-day trial has expired.");

            var remaining = Math.Max(1, (int)Math.Ceiling((end - now).TotalDays));
            return new LicenseStatusInfo(LicenseState.Trial, _machineCode, end, remaining,
                $"Trial active: {remaining} day(s) remaining.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or Win32Exception or FormatException)
        {
            return InvalidStatus("Local licensing data could not be verified or saved. " + ex.Message);
        }
    }

    /// <summary>Validates and stores a machine-bound lifetime or one-year activation key.</summary>
    public bool TryActivate(string activationKey, out string error)
    {
        error = string.Empty;
        try
        {
            if (!TryNormalizeKey(activationKey, out var normalizedKey))
            {
                error = "Activation key must contain exactly 64 hexadecimal characters.";
                return false;
            }

            LicenseKind? matchedKind = null;
            foreach (var kind in new[] { LicenseKind.Lifetime, LicenseKind.OneYear })
            {
                var expected = CreateActivationKey(_machineCode, kind);
                var expectedBytes = Convert.FromHexString(expected);
                var suppliedBytes = Convert.FromHexString(normalizedKey);
                if (CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes))
                {
                    matchedKind = kind;
                    break;
                }
            }

            if (matchedKind is null)
            {
                error = "This activation key is invalid or belongs to a different machine code.";
                return false;
            }

            Directory.CreateDirectory(_storageDirectory);
            var record = string.Join('|', "LICENSE", "1", matchedKind.Value.ToString().ToUpperInvariant(),
                _machineCode, DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture), normalizedKey);
            SaveProtected(Path.Combine(_storageDirectory, "license.dat"), record);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or Win32Exception or ArgumentException)
        {
            error = "Activation could not be stored on this computer. " + ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Canonicalization and key algorithm shared with Keygen/AlTajerPro_Keygen.html:
    /// remove non-ASCII alphanumeric separators, uppercase, require 16 hex digits;
    /// HMAC-SHA256 key = UTF-8 exact salt, message = UTF-8 "ALTAJERPRO|1|{LIFETIME|ONE_YEAR}|{16-digit code}".
    /// </summary>
    private static string CreateActivationKey(string machineCode, LicenseKind kind)
    {
        var normalizedCode = NormalizeMachineCode(machineCode);
        var plan = kind == LicenseKind.Lifetime ? "LIFETIME" : "ONE_YEAR";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(ActivationSalt));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{ProductTag}|{plan}|{normalizedCode}")));
    }

    private LicenseStatusInfo ReadAndValidateLicense(string path)
    {
        var fields = ReadProtected(path).Split('|');
        if (fields.Length != 6 || fields[0] != "LICENSE" || fields[1] != "1" || fields[3] != _machineCode ||
            !long.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out var activatedTicks) ||
            !IsValidUtcTicks(activatedTicks) || !TryNormalizeKey(fields[5], out var storedKey))
            return InvalidStatus("The protected activation record is invalid or does not match this computer.");

        var kind = fields[2] switch
        {
            "LIFETIME" => LicenseKind.Lifetime,
            "ONEYEAR" => LicenseKind.OneYear,
            _ => (LicenseKind?)null
        };
        if (kind is null)
            return InvalidStatus("The protected activation record contains an unknown license type.");

        var expected = Convert.FromHexString(CreateActivationKey(_machineCode, kind.Value));
        if (!CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(storedKey)))
            return InvalidStatus("The protected activation key failed validation.");

        if (kind == LicenseKind.Lifetime)
            return new LicenseStatusInfo(LicenseState.Lifetime, _machineCode, null, null, "Lifetime license active.");

        var expires = new DateTime(activatedTicks, DateTimeKind.Utc).AddYears(1);
        if (DateTime.UtcNow >= expires)
            return new LicenseStatusInfo(LicenseState.Expired, _machineCode, expires, 0, "The one-year license has expired.");
        return new LicenseStatusInfo(LicenseState.OneYear, _machineCode, expires, null, $"One-year license active until {expires:yyyy-MM-dd} UTC.");
    }

    private static string CreateMachineCode()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Machine-code generation requires Windows.");

        string? machineGuid = null;
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var cryptoKey = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography", writable: false);
            machineGuid = cryptoKey?.GetValue("MachineGuid") as string;
            if (!string.IsNullOrWhiteSpace(machineGuid))
                break;
        }

        if (string.IsNullOrWhiteSpace(machineGuid))
            throw new InvalidOperationException("Windows MachineGuid could not be read.");

        // Hash stable Windows machine identifiers; the source identifiers are never displayed as the code.
        var identity = $"ALTAJERPRO|1|MACHINEGUID|{machineGuid.Trim().ToUpperInvariant()}|COMPUTERNAME|{Environment.MachineName.Trim().ToUpperInvariant()}";
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
        var hex = Convert.ToHexString(digest.AsSpan(0, 8)); // 64 bits -> four readable hexadecimal groups
        return string.Join("-", Enumerable.Range(0, 4).Select(i => hex.Substring(i * 4, 4)));
    }

    private static string NormalizeMachineCode(string code)
    {
        var compact = new string(code.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        if (compact.Length != 16 || compact.Any(c => !Uri.IsHexDigit(c)))
            throw new ArgumentException("Machine code must contain exactly 16 hexadecimal characters.", nameof(code));
        return compact;
    }

    private static bool TryNormalizeKey(string? key, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(key))
            return false;
        var compact = new string(key.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        if (compact.Length != 64 || compact.Any(c => !Uri.IsHexDigit(c)))
            return false;
        normalized = compact;
        return true;
    }

    private string FormatTrialRecord(DateTime started, DateTime seen) =>
        string.Join('|', "TRIAL", "1", _machineCode,
            started.Ticks.ToString(CultureInfo.InvariantCulture), seen.Ticks.ToString(CultureInfo.InvariantCulture));

    private static bool IsValidUtcTicks(long ticks) => ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks;

    private LicenseStatusInfo InvalidStatus(string message) =>
        new(LicenseState.Invalid, _machineCode, null, null, message);

    private static void SaveProtected(string path, string plainText)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var protectedBytes = Protect(Encoding.UTF8.GetBytes(plainText));
        var tempPath = path + ".tmp";
        File.WriteAllBytes(tempPath, protectedBytes);
        File.Move(tempPath, path, overwrite: true);
    }

    private static string ReadProtected(string path) => Encoding.UTF8.GetString(Unprotect(File.ReadAllBytes(path)));

    // DPAPI CurrentUser protection is best-effort local concealment, not a security boundary.
    private static byte[] Protect(byte[] data) => TransformDpapi(data, protect: true);
    private static byte[] Unprotect(byte[] data) => TransformDpapi(data, protect: false);

    private static byte[] TransformDpapi(byte[] input, bool protect)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Windows DPAPI is required for local licensing data.");

        var inputPointer = Marshal.AllocHGlobal(input.Length);
        try
        {
            Marshal.Copy(input, 0, inputPointer, input.Length);
            var inputBlob = new DataBlob { Size = input.Length, Data = inputPointer };
            DataBlob outputBlob;
            var success = protect
                ? CryptProtectData(ref inputBlob, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out outputBlob)
                : CryptUnprotectData(ref inputBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out outputBlob);

            if (!success)
                throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                var result = new byte[outputBlob.Size];
                Marshal.Copy(outputBlob.Data, result, 0, result.Length);
                return result;
            }
            finally
            {
                if (outputBlob.Data != IntPtr.Zero)
                    _ = LocalFree(outputBlob.Data);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(inputPointer);
        }
    }

    private enum LicenseKind { Lifetime, OneYear }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Size;
        public IntPtr Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref DataBlob input, string? description, IntPtr optionalEntropy,
        IntPtr reserved, IntPtr prompt, int flags, out DataBlob output);

    [DllImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref DataBlob input, IntPtr description, IntPtr optionalEntropy,
        IntPtr reserved, IntPtr prompt, int flags, out DataBlob output);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
}
