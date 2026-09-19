using System.Buffers.Binary;
using System.Text;

namespace Azmiu.Api.Storage;

/// <summary>
/// Şəkildən metaməlumatı silir: telefon fotosunun EXIF-ində çəkildiyi yerin GPS koordinatı, cihaz və vaxt olur —
/// «itirilmiş əşya» elanının şəkli evin ünvanını verməməlidir. Piksellərə toxunulmur (yenidən kodlaşdırma yoxdur);
/// JPEG-də yalnız istiqamət (orientation) saxlanılır ki, şəkil yan dönməsin.
/// </summary>
/// <remarks>
/// Hər formatda icazə siyahısı işləyir: tanınan təsvir blokları saxlanılır, qalan hər şey (EXIF, XMP, mətn, istehsalçı
/// blokları, faylın sonundan sonrakı baytlar — məs. MPF ikinci şəkli və ya «Motion Photo» videosu) atılır.
/// Quruluş gözləniləndən fərqlidirsə (kəsilmiş fayl, yanlış blok ölçüsü) null qaytarılır: faylı olduğu kimi saxlamaq
/// GPS-in qalması demək olardı, ona görə belə şəkil qəbul olunmur.
/// </remarks>
public static class ImageMetadata
{
    public static byte[]? Strip(byte[] data, string extension) => extension switch
    {
        ".jpg" or ".jpeg" => StripJpeg(data),
        ".png" => StripPng(data),
        ".webp" => StripWebp(data),
        _ => null
    };

    // --- JPEG --------------------------------------------------------------------------------------
    // APP seqmentlərindən yalnız JFIF (APP0), ICC rəng profili (APP2) və Adobe (APP14) qalır; EXIF/XMP (APP1),
    // IPTC (APP13), şərhlər və istehsalçı blokları atılır. Fayl EOI markerində bitir.

    private const byte Soi = 0xD8, Eoi = 0xD9, Sos = 0xDA, App0 = 0xE0, App1 = 0xE1, App2 = 0xE2, App14 = 0xEE, Com = 0xFE;

    private static byte[]? StripJpeg(byte[] data)
    {
        if (data.Length < 4 || data[0] != 0xFF || data[1] != Soi)
            return null;

        using var output = new MemoryStream(data.Length);
        output.Write(data, 0, 2);

        ushort? orientation = null;
        var wroteOrientation = false;
        var sawScan = false;
        var i = 2;
        while (i + 2 <= data.Length)
        {
            if (data[i] != 0xFF)
                return null;

            var marker = data[i + 1];
            if (marker == 0xFF)
            {
                i++; // doldurucu bayt
                continue;
            }

            if (marker == Eoi)
            {
                if (!sawScan)
                    return null;
                output.Write(data, i, 2);
                return output.ToArray(); // EOI-dən sonrakı hər şey (ikinci şəkil, video) atılır
            }

            // Uzunluğu olmayan markerlər (RSTn, TEM).
            if (marker is >= 0xD0 and <= 0xD7 or 0x01)
            {
                output.Write(data, i, 2);
                i += 2;
                continue;
            }

            if (i + 4 > data.Length)
                return null;
            var length = (data[i + 2] << 8) | data[i + 3];
            if (length < 2 || i + 2 + length > data.Length)
                return null;

            var segment = new ReadOnlySpan<byte>(data, i, 2 + length);
            if (marker == App1)
                orientation ??= ReadOrientation(segment[4..]);

            if (Keep(marker, segment[4..]))
            {
                // İstiqamət JFIF/APP0-dan sonra, digər seqmentlərdən əvvəl yazılır.
                if (marker != App0)
                    WriteOrientation(output, orientation, ref wroteOrientation);
                output.Write(segment);
            }

            i += 2 + length;

            if (marker == Sos)
            {
                // Sıxılmış məlumat növbəti markerə qədər gedir: FF00 (qaçırılmış bayt) və RSTn onun içindədir.
                var end = ScanEnd(data, i);
                if (end < 0)
                    return null;
                output.Write(data, i, end - i);
                i = end;
                sawScan = true;
            }
        }

        return null; // EOI yoxdur — fayl kəsilib
    }

    private static bool Keep(byte marker, ReadOnlySpan<byte> payload) => marker switch
    {
        App0 or App14 => true,
        App2 => payload.StartsWith("ICC_PROFILE\0"u8),
        >= 0xE0 and <= 0xEF => false, // EXIF/XMP, MPF, IPTC və istehsalçı blokları
        Com => false,
        _ => true
    };

    /// <summary>Skan məlumatının sonu — növbəti həqiqi markerin yeri; tapılmasa -1.</summary>
    private static int ScanEnd(byte[] data, int start)
    {
        for (var j = start; j + 1 < data.Length; j++)
        {
            if (data[j] != 0xFF)
                continue;

            var next = data[j + 1];
            if (next == 0x00 || next is >= 0xD0 and <= 0xD7)
            {
                j++;
                continue;
            }
            if (next == 0xFF)
                continue; // markerdən əvvəlki doldurucu

            return j;
        }
        return -1;
    }

    private static void WriteOrientation(Stream output, ushort? orientation, ref bool written)
    {
        if (written || orientation is not (>= 2 and <= 8))
            return;

        // Minimal EXIF: TIFF başlığı (little-endian) və bir girişli IFD0 — yalnız Orientation (0x0112).
        Span<byte> exif = stackalloc byte[2 + 2 + 6 + 8 + 2 + 12 + 4];
        exif[0] = 0xFF;
        exif[1] = App1;
        BinaryPrimitives.WriteUInt16BigEndian(exif[2..], (ushort)(exif.Length - 2));
        "Exif\0\0"u8.CopyTo(exif[4..]);
        var tiff = exif[10..];
        "II*\0"u8.CopyTo(tiff);
        BinaryPrimitives.WriteUInt32LittleEndian(tiff[4..], 8);
        BinaryPrimitives.WriteUInt16LittleEndian(tiff[8..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(tiff[10..], 0x0112);
        BinaryPrimitives.WriteUInt16LittleEndian(tiff[12..], 3); // SHORT
        BinaryPrimitives.WriteUInt32LittleEndian(tiff[14..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(tiff[18..], orientation.Value);
        BinaryPrimitives.WriteUInt32LittleEndian(tiff[22..], 0); // növbəti IFD yoxdur
        output.Write(exif);
        written = true;
    }

    /// <summary>APP1 məzmunu: «Exif\0\0» + TIFF. IFD0-dakı Orientation etiketi oxunur.</summary>
    private static ushort? ReadOrientation(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < 14 || !payload[..6].SequenceEqual("Exif\0\0"u8))
            return null;

        var tiff = payload[6..];
        var little = tiff[0] == (byte)'I' && tiff[1] == (byte)'I';
        if (!little && !(tiff[0] == (byte)'M' && tiff[1] == (byte)'M'))
            return null;

        ushort U16(ReadOnlySpan<byte> s) => little ? BinaryPrimitives.ReadUInt16LittleEndian(s) : BinaryPrimitives.ReadUInt16BigEndian(s);
        uint U32(ReadOnlySpan<byte> s) => little ? BinaryPrimitives.ReadUInt32LittleEndian(s) : BinaryPrimitives.ReadUInt32BigEndian(s);

        var ifd = U32(tiff[4..]);
        if (ifd + 2 > tiff.Length)
            return null;

        var count = U16(tiff[(int)ifd..]);
        for (var n = 0; n < count; n++)
        {
            var entry = (int)ifd + 2 + n * 12;
            if (entry + 12 > tiff.Length)
                return null;
            if (U16(tiff[entry..]) == 0x0112)
                return U16(tiff[(entry + 8)..]);
        }
        return null;
    }

    // --- PNG: təsvir və rəng blokları qalır; mətn, vaxt, EXIF və naməlum bloklar atılır; fayl IEND-də bitir ---------

    private static readonly HashSet<string> PngKeptChunks = new(StringComparer.Ordinal)
    {
        "IHDR", "PLTE", "IDAT", "IEND",
        "tRNS", "cHRM", "gAMA", "iCCP", "sBIT", "sRGB", "cICP", "bKGD", "pHYs",
        "acTL", "fcTL", "fdAT" // animasiyalı PNG
    };

    private static byte[]? StripPng(byte[] data)
    {
        if (data.Length < 8)
            return null;

        using var output = new MemoryStream(data.Length);
        output.Write(data, 0, 8);

        var i = 8;
        while (i + 12 <= data.Length)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(i));
            if (length > int.MaxValue || i + 12 + (long)length > data.Length)
                return null;

            var type = Encoding.ASCII.GetString(data, i + 4, 4);
            var total = 12 + (int)length;
            if (PngKeptChunks.Contains(type))
                output.Write(data, i, total);
            else if (char.IsAsciiLetterUpper(type[0]))
                return null; // naməlum kritik blok — dekoder onsuz şəkli aça bilməz

            i += total;
            if (type == "IEND")
                return output.ToArray();
        }

        return null; // IEND yoxdur — fayl kəsilib
    }

    // --- WebP: təsvir blokları qalır, EXIF/XMP və naməlumlar atılır, VP8X-də onların bayraqları sıfırlanır ---------

    private static readonly HashSet<string> WebpKeptChunks = new(StringComparer.Ordinal)
    {
        "VP8 ", "VP8L", "VP8X", "ALPH", "ANIM", "ANMF", "ICCP"
    };

    private static byte[]? StripWebp(byte[] data)
    {
        if (data.Length < 12)
            return null;

        // RIFF ölçüsündən sonrakı baytlar faylın hissəsi deyil — onlara baxılmır.
        var riffSize = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4));
        if (riffSize < 4 || 8 + (long)riffSize > data.Length)
            return null;
        var end = 8 + (int)riffSize;

        using var output = new MemoryStream(end);
        output.Write(data, 0, 12);

        var i = 12;
        while (i + 8 <= end)
        {
            var type = Encoding.ASCII.GetString(data, i, 4);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i + 4));
            if (i + 8 + (long)size > end)
                return null;

            var chunkLength = (int)Math.Min(8 + (long)size + (size % 2), end - i);
            if (WebpKeptChunks.Contains(type))
            {
                var chunk = data.AsSpan(i, chunkLength).ToArray();
                if (type == "VP8X" && chunk.Length > 8)
                    chunk[8] &= unchecked((byte)~(0x08 | 0x04)); // EXIF və XMP bayraqları
                output.Write(chunk);
            }

            i += chunkLength;
        }

        var result = output.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), (uint)(result.Length - 8));
        return result;
    }
}
