using System.Globalization;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;

namespace AlTajerPro.Services;

/// <summary>Creates EAN-13 values and renders them using native WPF drawing primitives.</summary>
public static class BarcodeService
{
    private const string LeftOddPatterns = "0001101 0011001 0010011 0111101 0100011 0110001 0101111 0111011 0110111 0001011";
    private const string LeftEvenPatterns = "0100111 0110011 0011011 0100001 0011101 0111001 0000101 0010001 0001001 0010111";
    private const string RightPatterns = "1110010 1100110 1101100 1000010 1011100 1001110 1010000 1000100 1001000 1110100";
    private static readonly string[] ParityPatterns =
    [
        "OOOOOO", "OOEOEE", "OOEEOE", "OOEEEO",
        "OEOOEE", "OEEOOE", "OEEEOO", "OEOEOE", "OEOEEO", "OEEOEO"
    ];

    /// <summary>Creates a 13-digit EAN-13 code whose first three digits are 200.</summary>
    public static string GenerateEan13()
    {
        Span<char> digits = stackalloc char[13];
        digits[0] = '2';
        digits[1] = '0';
        digits[2] = '0';
        for (var i = 3; i < 12; i++)
            digits[i] = (char)('0' + RandomNumberGenerator.GetInt32(0, 10));
        digits[12] = (char)('0' + CalculateCheckDigit(digits[..12]));
        return new string(digits);
    }

    /// <summary>Returns true only for a 13-digit EAN-13 value with a correct check digit.</summary>
    public static bool IsValidEan13(string? code)
    {
        if (code is null || code.Length != 13)
            return false;
        for (var i = 0; i < code.Length; i++)
            if (code[i] is < '0' or > '9')
                return false;
        return CalculateCheckDigit(code.AsSpan(0, 12)) == code[12] - '0';
    }

    /// <summary>Creates a scalable WPF barcode preview for a valid EAN-13 value.</summary>
    public static FrameworkElement CreateBarcodeVisual(string code, double barHeight = 62)
    {
        if (!IsValidEan13(code))
            throw new ArgumentException("A valid 13-digit EAN-13 code is required.", nameof(code));
        if (double.IsNaN(barHeight) || double.IsInfinity(barHeight) || barHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(barHeight), "Bar height must be positive and finite.");

        return new Ean13Preview(code, barHeight);
    }

    private static int CalculateCheckDigit(ReadOnlySpan<char> firstTwelveDigits)
    {
        var sum = 0;
        for (var i = 0; i < 12; i++)
        {
            var digit = firstTwelveDigits[i] - '0';
            sum += digit * (i % 2 == 0 ? 1 : 3);
        }
        return (10 - sum % 10) % 10;
    }

    private static string Pattern(string encodedPatterns, int digit) =>
        encodedPatterns.Split(' ')[digit];

    private sealed class Ean13Preview(string code, double barHeight) : FrameworkElement
    {
        private const double HorizontalPadding = 12;
        private const double TopPadding = 3;
        private const double TextHeight = 20;
        private readonly string _modules = Encode(code);

        protected override Size MeasureOverride(Size availableSize)
        {
            var desiredWidth = 320d;
            if (!double.IsInfinity(availableSize.Width))
                desiredWidth = Math.Min(desiredWidth, availableSize.Width);
            return new Size(Math.Max(150, desiredWidth), barHeight + TextHeight + TopPadding + 4);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            base.OnRender(drawingContext);
            var width = ActualWidth > 0 ? ActualWidth : 320;
            drawingContext.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, barHeight + TextHeight + TopPadding + 4));

            var moduleWidth = Math.Max(0.1, (width - HorizontalPadding * 2) / _modules.Length);
            var barTop = TopPadding;
            for (var i = 0; i < _modules.Length; i++)
            {
                if (_modules[i] != '1')
                    continue;
                var isGuard = i < 3 || (i >= 45 && i < 50) || i >= 92;
                var height = barHeight + (isGuard ? 7 : 0);
                var x = HorizontalPadding + i * moduleWidth;
                drawingContext.DrawRectangle(Brushes.Black, null,
                    new Rect(x, barTop, moduleWidth + 0.25, height));
            }

            var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            var formatted = new FormattedText(code, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                typeface, 13, Brushes.Black, pixelsPerDip);
            drawingContext.DrawText(formatted,
                new Point(Math.Max(0, (width - formatted.Width) / 2), barTop + barHeight + 7));
        }

        private static string Encode(string value)
        {
            var parity = ParityPatterns[value[0] - '0'];
            var modules = new System.Text.StringBuilder(95);
            modules.Append("101");
            for (var i = 1; i <= 6; i++)
            {
                var digit = value[i] - '0';
                var pattern = parity[i - 1] == 'O' ? Pattern(LeftOddPatterns, digit) : Pattern(LeftEvenPatterns, digit);
                modules.Append(pattern);
            }
            modules.Append("01010");
            for (var i = 7; i <= 12; i++)
                modules.Append(Pattern(RightPatterns, value[i] - '0'));
            modules.Append("101");
            return modules.ToString();
        }
    }
}
