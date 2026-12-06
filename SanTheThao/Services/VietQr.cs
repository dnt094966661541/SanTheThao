using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using QRCoder;

namespace SanTheThao.Services;

public record BankInfo(string Name, string Bin);

public static class VietQr
{
    // Mã BIN của các ngân hàng phổ biến. Bạn nên quét thử một mã bằng app ngân hàng của mình để chắc chắn.
    public static readonly List<BankInfo> Banks = new()
    {
        new("Vietcombank", "970436"), new("VietinBank", "970415"), new("BIDV", "970418"), new("Agribank", "970405"),
        new("Techcombank", "970407"), new("MB Bank", "970422"), new("ACB", "970416"), new("VPBank", "970432"),
        new("TPBank", "970423"), new("Sacombank", "970403"), new("HDBank", "970437"), new("VIB", "970441"),
        new("SHB", "970443"), new("OCB", "970448"), new("MSB", "970426"), new("SeABank", "970440"),
        new("Eximbank", "970431"), new("LPBank", "970449"), new("NCB", "970419"), new("ABBank", "970425"),
        new("Nam A Bank", "970428"), new("Bac A Bank", "970409"), new("PVcomBank", "970412"), new("SCB", "970429"),
        new("Shinhan Bank", "970424"),
    };

    private static string Tlv(string tag, string value) => $"{tag}{value.Length:00}{value}";

    // Chuỗi VietQR chuyển khoản nhanh đến tài khoản, có số tiền và nội dung
    public static string BuildPayload(string bin, string account, long amount, string memo)
    {
        var beneficiary = Tlv("00", bin) + Tlv("01", account);
        var merchant = Tlv("00", "A000000727") + Tlv("01", beneficiary) + Tlv("02", "QRIBFTTA");

        var sb = new StringBuilder();
        sb.Append(Tlv("00", "01"));
        sb.Append(Tlv("01", "12"));
        sb.Append(Tlv("38", merchant));
        sb.Append(Tlv("53", "704"));
        if (amount > 0) sb.Append(Tlv("54", amount.ToString(CultureInfo.InvariantCulture)));
        sb.Append(Tlv("58", "VN"));
        if (!string.IsNullOrEmpty(memo)) sb.Append(Tlv("62", Tlv("08", memo)));
        sb.Append("6304");
        sb.Append(Crc16(sb.ToString()));
        return sb.ToString();
    }

    private static string Crc16(string s)
    {
        ushort crc = 0xFFFF;
        foreach (var b in Encoding.ASCII.GetBytes(s))
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
        }
        return crc.ToString("X4");
    }

    // Nội dung chuyển khoản không dấu, tối đa 25 ký tự
    public static string Memo(string bookingCode, string name)
    {
        var text = $"STT {bookingCode} {Ascii(name)}".Trim();
        return text.Length > 25 ? text[..25].TrimEnd() : text;
    }

    public static string Ascii(string s)
    {
        var d = (s ?? "").Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsAsciiLetterOrDigit(c) || c == ' ') sb.Append(c);
        }
        return Regex.Replace(sb.ToString().Trim(), @"\s+", " ");
    }

    public static byte[] Png(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(12);
    }
}