using System.Net;
using System.Net.Http.Json;
using System.Text;
using Azmiu.Api.Announcements;
using Azmiu.Api.Storage;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Azmiu.Tests;

/// <summary>
/// Elanın müddəti və şəkli: tələbə elanı seçilən son gündən sonra lentdən çıxır (müəllif görür və uzada bilər),
/// bir ay sonra silinir; şəklin metaməlumatı (GPS) yüklənəndə silinir.
/// </summary>
public class AnnouncementLifetimeTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public AnnouncementLifetimeTests(ApiFactory factory) => _factory = factory;

    private async Task<(HttpClient Client, Guid Id)> StudentAsync()
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), await _factory.CreateStudentAsync());
        return (_factory.CreateClient(auth.AccessToken), auth.User.Id);
    }

    private async Task<HttpClient> AdminAsync()
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        return _factory.CreateClient(auth.AccessToken);
    }

    private static CreateAnnouncementRequest Request(string title, DateOnly? lastDay = null, bool official = false) => new()
    {
        Title = title,
        Body = "Qara kürək çantası tapılıb, sahibi yazsın.",
        Category = official ? AnnouncementCategory.General : AnnouncementCategory.LostFound,
        Official = official,
        ExpiresOn = lastDay
    };

    private static async Task<AnnouncementDto> CreateAsync(HttpClient client, CreateAnnouncementRequest request)
    {
        using var response = await client.PostAsJsonAsync("/api/announcements", request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<AnnouncementDto>())!;
    }

    private Task ExpireAsync(int id, TimeSpan ago) => _factory.WithDbAsync(async db =>
    {
        var item = await db.Announcements.SingleAsync(a => a.Id == id);
        item.ExpiresAt = DateTime.UtcNow - ago;
        await db.SaveChangesAsync();
    });

    [Fact]
    public async Task StudentAnnouncement_Expires_WithinTheAllowedRange()
    {
        var (student, _) = await StudentAsync();
        using var _s = student;

        var standard = await CreateAsync(student, Request("Standart müddətli elan"));
        Assert.Equal(AzClock.Today.AddDays(AnnouncementRules.StudentDefaultDays), standard.LastDay);
        Assert.False(standard.IsExpired);

        var week = await CreateAsync(student, Request("Bir həftəlik elan", AzClock.Today.AddDays(7)));
        Assert.Equal(AzClock.Today.AddDays(7), week.LastDay);

        using (var tooLong = await student.PostAsJsonAsync("/api/announcements", Request("Çox uzun elan", AzClock.Today.AddDays(61))))
        {
            Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
            Assert.Contains("60 gün", await ApiError.ReadAsync(tooLong));
        }
        using (var past = await student.PostAsJsonAsync("/api/announcements", Request("Keçmiş tarixli elan", AzClock.Today.AddDays(-1))))
            Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);

        // Rəsmi elan standart olaraq müddətsizdir.
        using var admin = await AdminAsync();
        var official = await CreateAsync(admin, Request("Müddətsiz rəsmi elan", official: true));
        Assert.Null(official.ExpiresAt);
    }

    [Fact]
    public async Task ExpiredAnnouncement_IsHidden_ButTheAuthorSeesAndExtendsIt()
    {
        var (author, _) = await StudentAsync();
        var (other, _) = await StudentAsync();
        using var _a = author;
        using var _o = other;
        using var anonymous = _factory.CreateClient();

        var item = await CreateAsync(author, Request("Müddəti bitən elan " + Guid.NewGuid().ToString("N")[..5]));
        await ExpireAsync(item.Id, TimeSpan.FromHours(1));

        var feed = await anonymous.GetFromJsonAsync<PagedResult<AnnouncementDto>>("/api/announcements?source=1&pageSize=50");
        Assert.DoesNotContain(feed!.Items, a => a.Id == item.Id);
        using (var hidden = await anonymous.GetAsync($"/api/announcements/{item.Id}"))
            Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        using (var hiddenForOthers = await other.GetAsync($"/api/announcements/{item.Id}"))
            Assert.Equal(HttpStatusCode.NotFound, hiddenForOthers.StatusCode);

        var own = await author.GetFromJsonAsync<AnnouncementDto>($"/api/announcements/{item.Id}");
        Assert.True(own!.IsExpired);
        var mine = await author.GetFromJsonAsync<PagedResult<AnnouncementDto>>("/api/announcements?mine=true");
        Assert.Contains(mine!.Items, a => a.Id == item.Id && a.IsExpired);

        using var admin = await AdminAsync();
        var adminList = await admin.GetFromJsonAsync<PagedResult<AnnouncementDto>>("/api/announcements?includeExpired=true&pageSize=50");
        Assert.Contains(adminList!.Items, a => a.Id == item.Id);

        // Uzadılır: yeni son gün — elan yenidən hamıya görünür.
        var request = Request(item.Title, AzClock.Today.AddDays(14));
        using (var extended = await author.PutAsJsonAsync($"/api/announcements/{item.Id}", request))
            Assert.Equal(HttpStatusCode.OK, extended.StatusCode);
        using var visible = await anonymous.GetAsync($"/api/announcements/{item.Id}");
        Assert.Equal(HttpStatusCode.OK, visible.StatusCode);
    }

    [Fact]
    public async Task Purge_RemovesLongExpiredStudentAnnouncements_WithTheirImages()
    {
        var (author, _) = await StudentAsync();
        using var _a = author;
        using var admin = await AdminAsync();

        var student = await CreateAsync(author, Request("Köhnə tələbə elanı"));
        using (var uploaded = await author.PutAsync($"/api/announcements/{student.Id}/image", ImageForm(TestImages.JpegWithGps(), "foto.jpg")))
            Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        var official = await CreateAsync(admin, Request("Köhnə rəsmi elan", AzClock.Today.AddDays(3), official: true));
        var recent = await CreateAsync(author, Request("Təzə bitmiş elan"));

        await ExpireAsync(student.Id, TimeSpan.FromDays(AnnouncementRules.PurgeAfterDays + 1));
        await ExpireAsync(official.Id, TimeSpan.FromDays(AnnouncementRules.PurgeAfterDays + 1));
        await ExpireAsync(recent.Id, TimeSpan.FromDays(2));

        string? imagePath = null;
        await _factory.WithDbAsync(async db => imagePath = await db.Announcements.Where(a => a.Id == student.Id).Select(a => a.ImagePath).SingleAsync());
        using var scope = _factory.Services.CreateScope();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        Assert.True(await storage.ExistsAsync(imagePath!));

        await scope.ServiceProvider.GetRequiredService<IAnnouncementService>().PurgeExpiredAsync();

        await _factory.WithDbAsync(async db =>
        {
            Assert.False(await db.Announcements.AnyAsync(a => a.Id == student.Id));
            Assert.True(await db.Announcements.AnyAsync(a => a.Id == official.Id));
            Assert.True(await db.Announcements.AnyAsync(a => a.Id == recent.Id));
        });
        Assert.False(await storage.ExistsAsync(imagePath!));
    }

    [Fact]
    public async Task Image_IsStrippedOfGps_KeepsOrientation_AndOnlyTheAuthorManagesIt()
    {
        var (author, _) = await StudentAsync();
        var (other, _) = await StudentAsync();
        using var _a = author;
        using var _o = other;
        using var anonymous = _factory.CreateClient();

        var item = await CreateAsync(author, Request("Şəkilli elan"));

        using (var forbidden = await other.PutAsync($"/api/announcements/{item.Id}/image", ImageForm(TestImages.JpegWithGps(), "a.jpg")))
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using (var fake = await author.PutAsync($"/api/announcements/{item.Id}/image", ImageForm(Encoding.UTF8.GetBytes("bu şəkil deyil"), "a.jpg")))
        {
            Assert.Equal(HttpStatusCode.BadRequest, fake.StatusCode);
            Assert.Contains("uzantısına uyğun gəlmir", await ApiError.ReadAsync(fake));
        }

        using var uploaded = await author.PutAsync($"/api/announcements/{item.Id}/image", ImageForm(TestImages.JpegWithGps(), "telefon.JPG"));
        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        var withImage = (await uploaded.Content.ReadFromJsonAsync<AnnouncementDto>())!;
        Assert.NotNull(withImage.ImageVersion);

        using var image = await anonymous.GetAsync($"/api/announcements/{item.Id}/image");
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/jpeg", image.Content.Headers.ContentType!.MediaType);
        Assert.Contains("public", image.Headers.CacheControl!.ToString());

        var bytes = await image.Content.ReadAsByteArrayAsync();
        Assert.DoesNotContain(TestImages.Secret, Encoding.Latin1.GetString(bytes));
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, bytes[..4]);
        Assert.Equal(6, TestImages.OrientationOf(bytes));
        Assert.EndsWith("ÿÙ", Encoding.Latin1.GetString(bytes));

        // Müddəti bitmiş elanın şəkli də başqalarına görünmür.
        await ExpireAsync(item.Id, TimeSpan.FromMinutes(5));
        using (var hidden = await anonymous.GetAsync($"/api/announcements/{item.Id}/image"))
            Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        using (var own = await author.GetAsync($"/api/announcements/{item.Id}/image"))
        {
            Assert.Equal(HttpStatusCode.OK, own.StatusCode);
            Assert.Contains("no-store", own.Headers.CacheControl!.ToString());
        }

        using var removed = await author.DeleteAsync($"/api/announcements/{item.Id}/image");
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Null((await removed.Content.ReadFromJsonAsync<AnnouncementDto>())!.ImageVersion);
    }

    [Fact]
    public async Task DeletingTheAnnouncement_RemovesItsImageFile()
    {
        var (author, _) = await StudentAsync();
        using var _a = author;
        var item = await CreateAsync(author, Request("Silinəcək şəkilli elan"));
        using (var uploaded = await author.PutAsync($"/api/announcements/{item.Id}/image", ImageForm(TestImages.Png(), "sekil.png")))
            Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);

        string? path = null;
        await _factory.WithDbAsync(async db => path = await db.Announcements.Where(a => a.Id == item.Id).Select(a => a.ImagePath).SingleAsync());
        Assert.EndsWith(".png", path);

        using (var deleted = await author.DeleteAsync($"/api/announcements/{item.Id}"))
            Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);

        using var scope = _factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<IFileStorage>().ExistsAsync(path!));
    }

    private static MultipartFormDataContent ImageForm(byte[] bytes, string name) => new()
    {
        { new ByteArrayContent(bytes), "file", name }
    };
}

/// <summary>Dekodlaşdırılmayan, amma quruluşu düzgün olan test şəkilləri — server pikselə baxmır.</summary>
internal static class TestImages
{
    public const string Secret = "GPS-40.3777N-49.8920E";

    public static byte[] JpegWithGps()
    {
        using var jpeg = new MemoryStream();
        jpeg.Write(new byte[] { 0xFF, 0xD8 });
        Segment(jpeg, 0xE0, Encoding.ASCII.GetBytes("JFIF\0\0\0\0\0\0"));

        // EXIF: IFD0-da Orientation = 6 və içində «gizli» GPS mətni olan ASCII etiket.
        var tiff = new MemoryStream();
        tiff.Write("MM\0*"u8);
        tiff.Write(new byte[] { 0, 0, 0, 8 });
        tiff.Write(new byte[] { 0, 2 });
        tiff.Write(new byte[] { 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, 6, 0, 0 });
        var secret = Encoding.ASCII.GetBytes(Secret + "\0");
        tiff.Write(new byte[] { 0x01, 0x0E, 0, 2, 0, 0, 0, (byte)secret.Length, 0, 0, 0, 38 });
        tiff.Write(new byte[] { 0, 0, 0, 0 });
        tiff.Write(secret);
        Segment(jpeg, 0xE1, "Exif\0\0"u8.ToArray().Concat(tiff.ToArray()).ToArray());

        Segment(jpeg, 0xFE, Encoding.ASCII.GetBytes("Kamera: " + Secret));
        Segment(jpeg, 0xDB, new byte[65]);
        jpeg.Write(new byte[] { 0xFF, 0xDA, 0x00, 0x08, 1, 1, 0, 0, 0x3F, 0, 0x12, 0x34, 0x56, 0xFF, 0xD9 });
        return jpeg.ToArray();
    }

    /// <summary>JPEG: ICC (qalmalı), MPF və istehsalçı APP blokları, FF00/RST olan skan və EOI-dən sonra GPS-li «ikinci şəkil».</summary>
    public static byte[] JpegWithTrailers()
    {
        using var jpeg = new MemoryStream();
        jpeg.Write(new byte[] { 0xFF, 0xD8 });
        Segment(jpeg, 0xE0, Encoding.ASCII.GetBytes("JFIF\0\0\0\0\0\0"));
        Segment(jpeg, 0xE2, Encoding.ASCII.GetBytes("ICC_PROFILE\0\u0001\u0001profil"));
        Segment(jpeg, 0xE2, Encoding.ASCII.GetBytes("MPF\0" + Secret));
        Segment(jpeg, 0xE4, Encoding.ASCII.GetBytes("Vendor " + Secret));
        Segment(jpeg, 0xDB, new byte[65]);
        jpeg.Write(new byte[] { 0xFF, 0xDA, 0x00, 0x08, 1, 1, 0, 0, 0x3F, 0, 0x12, 0xFF, 0x00, 0x34, 0xFF, 0xD0, 0x56, 0xFF, 0xD9 });

        // EOI-dən sonra: MPF-in ikinci şəkli (öz EXIF-i ilə) və video.
        jpeg.Write(new byte[] { 0xFF, 0xD8 });
        Segment(jpeg, 0xE1, Encoding.ASCII.GetBytes("Exif\0\0" + Secret));
        jpeg.Write(new byte[] { 0xFF, 0xD9 });
        jpeg.Write(Encoding.ASCII.GetBytes("ftypmp42 " + Secret));
        return jpeg.ToArray();
    }

    public static byte[] PngWithPrivateChunk()
    {
        using var png = new MemoryStream();
        png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        Chunk(png, "IHDR", new byte[13]);
        Chunk(png, "prVt", Encoding.ASCII.GetBytes(Secret));
        Chunk(png, "IDAT", new byte[] { 1, 2, 3 });
        Chunk(png, "IEND", Array.Empty<byte>());
        return png.ToArray();
    }

    public static byte[] Png()
    {
        using var png = new MemoryStream();
        png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        Chunk(png, "IHDR", new byte[13]);
        Chunk(png, "tEXt", Encoding.ASCII.GetBytes("Comment\0" + Secret));
        Chunk(png, "IDAT", new byte[] { 1, 2, 3 });
        Chunk(png, "IEND", Array.Empty<byte>());
        return png.ToArray();
    }

    public static byte[] WebpWithExif()
    {
        using var body = new MemoryStream();
        body.Write("WEBP"u8);
        RiffChunk(body, "VP8X", new byte[] { 0x0C, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
        RiffChunk(body, "EXIF", Encoding.ASCII.GetBytes(Secret));
        RiffChunk(body, "VP8 ", new byte[] { 1, 2, 3, 4 });
        var content = body.ToArray();

        using var webp = new MemoryStream();
        webp.Write("RIFF"u8);
        webp.Write(BitConverter.GetBytes(content.Length));
        webp.Write(content);
        return webp.ToArray();
    }

    /// <summary>Minimal EXIF-dəki Orientation (little-endian, ImageMetadata-nın yazdığı kimi); yoxdursa null.</summary>
    public static int? OrientationOf(byte[] jpeg)
    {
        var index = Encoding.Latin1.GetString(jpeg).IndexOf("Exif\0\0II*\0", StringComparison.Ordinal);
        if (index < 0)
            return null;
        var tiff = index + 6;
        return jpeg[tiff + 10] == 0x12 && jpeg[tiff + 11] == 0x01 ? jpeg[tiff + 18] : null;
    }

    private static void Segment(Stream stream, byte marker, byte[] payload)
    {
        stream.Write(new byte[] { 0xFF, marker, (byte)((payload.Length + 2) >> 8), (byte)((payload.Length + 2) & 0xFF) });
        stream.Write(payload);
    }

    private static void Chunk(Stream stream, string type, byte[] data)
    {
        stream.Write(new[] { (byte)(data.Length >> 24), (byte)(data.Length >> 16), (byte)(data.Length >> 8), (byte)data.Length });
        stream.Write(Encoding.ASCII.GetBytes(type));
        stream.Write(data);
        stream.Write(new byte[4]);
    }

    private static void RiffChunk(Stream stream, string type, byte[] data)
    {
        stream.Write(Encoding.ASCII.GetBytes(type));
        stream.Write(BitConverter.GetBytes(data.Length));
        stream.Write(data);
        if (data.Length % 2 == 1)
            stream.WriteByte(0);
    }
}

public class ImageMetadataTests
{
    [Fact]
    public void Png_LosesTextChunks_ButKeepsImageData()
    {
        var clean = ImageMetadata.Strip(TestImages.Png(), ".png")!;
        var text = Encoding.Latin1.GetString(clean);

        Assert.DoesNotContain(TestImages.Secret, text);
        Assert.Contains("IHDR", text);
        Assert.Contains("IDAT", text);
        Assert.EndsWith("IEND\0\0\0\0", text);
    }

    [Fact]
    public void Webp_LosesExif_AndItsFlag_WithCorrectRiffSize()
    {
        var clean = ImageMetadata.Strip(TestImages.WebpWithExif(), ".webp")!;
        var text = Encoding.Latin1.GetString(clean);

        Assert.DoesNotContain(TestImages.Secret, text);
        Assert.Contains("VP8 ", text);
        Assert.Equal(clean.Length - 8, BitConverter.ToInt32(clean, 4));
        var flags = clean[text.IndexOf("VP8X", StringComparison.Ordinal) + 8];
        Assert.Equal(0, flags & 0x0C);
    }

    [Fact]
    public void Jpeg_WithoutOrientation_GetsNoExifAtAll()
    {
        var jpeg = TestImages.JpegWithGps();
        // Orientation-u 1-ə (normal) çevir — onda heç bir EXIF yazılmamalıdır.
        var text = Encoding.Latin1.GetString(jpeg);
        var entry = text.IndexOf("\0", StringComparison.Ordinal);
        jpeg[entry + 9] = 1;

        var clean = ImageMetadata.Strip(jpeg, ".jpg")!;
        Assert.DoesNotContain("Exif", Encoding.Latin1.GetString(clean));
        Assert.DoesNotContain(TestImages.Secret, Encoding.Latin1.GetString(clean));
    }

    /// <summary>Kəsilmiş fayl olduğu kimi saxlanılmır — içindəki GPS də qalardı.</summary>
    [Fact]
    public void TruncatedJpeg_IsRejected_InsteadOfKeptWithExif()
    {
        var jpeg = TestImages.JpegWithGps();
        var truncated = jpeg[..(Encoding.Latin1.GetString(jpeg).IndexOf(TestImages.Secret, StringComparison.Ordinal) + 4)];

        Assert.Null(ImageMetadata.Strip(truncated, ".jpg"));
        Assert.Null(ImageMetadata.Strip(TestImages.Png()[..40], ".png"));
    }

    /// <summary>
    /// Telefon fotosunun EOI-dən sonrakı ikinci şəkli (MPF) və ya «Motion Photo» videosu da yer məlumatı daşıyır —
    /// fayl EOI-də kəsilir; APP blokları icazə siyahısı ilədir (ICC qalır), skan məlumatı toxunulmaz qalır.
    /// </summary>
    [Fact]
    public void Jpeg_IsCutAtEndOfImage_AndKeepsOnlyKnownAppSegments()
    {
        var clean = ImageMetadata.Strip(TestImages.JpegWithTrailers(), ".jpg")!;
        var text = Encoding.Latin1.GetString(clean);

        Assert.DoesNotContain(TestImages.Secret, text);
        Assert.DoesNotContain("MPF", text);
        Assert.Contains("ICC_PROFILE", text);
        Assert.Contains("\u0012\u00FF\u0000\u0034\u00FF\u00D0\u0056", text); // FF00 və RST skanın içindədir
        Assert.EndsWith("\u00FF\u00D9", text);
    }

    [Fact]
    public void Png_DropsUnknownAncillaryChunks_AndWebpIgnoresBytesAfterRiff()
    {
        var png = ImageMetadata.Strip(TestImages.PngWithPrivateChunk(), ".png")!;
        Assert.DoesNotContain(TestImages.Secret, Encoding.Latin1.GetString(png));
        Assert.Contains("IDAT", Encoding.Latin1.GetString(png));

        var webp = TestImages.WebpWithExif();
        var clean = ImageMetadata.Strip([.. webp, .. Encoding.ASCII.GetBytes("EXIF\u0010\0\0\0" + TestImages.Secret)], ".webp")!;
        Assert.DoesNotContain(TestImages.Secret, Encoding.Latin1.GetString(clean));
        Assert.Equal(clean.Length - 8, BitConverter.ToInt32(clean, 4));
    }
}
