using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.SiteContent;

/// <summary>
/// Ana səhifənin ilkin məzmunu: xidmət kartları, «Haqqımızda» blokları və FAQ. Bir dəfə yazılır (produksiyada da —
/// migrate işi ilə), sonra admin dəyişir. Hamısını silsə yenidən yaranmır — bunu <see cref="SeededKey"/> işarəsi saxlayır.
/// Rəylər doldurulmur: uydurma tələbə rəyi olmasın, bölmə admin real rəy əlavə edəndə görünür.
/// </summary>
public static class SiteContentDefaults
{
    public const string SeededKey = SiteContentService.KeyPrefix + "__seeded";

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.SiteSettings.AnyAsync(s => s.Key == SeededKey, ct))
            return;

        db.ServiceCards.AddRange(Services());
        db.AboutBlocks.AddRange(About());
        db.FaqItems.AddRange(Faq());
        db.SiteSettings.Add(new SiteSetting { Key = SeededKey, Value = DateTime.UtcNow.ToString("O") });
        await db.SaveChangesAsync(ct);
    }

    public static ServiceCard[] Services() =>
    [
        new()
        {
            Label = "Cədvəl", Title = "Üst, yoxsa alt həftə?", Icon = "fa-regular fa-calendar-check",
            Text = "Portal bu həftənin növünü semestrin başlanğıcından özü hesablayır və qrupunun dərslərini gün-gün göstərir. "
                   + "Bayramlar və imtahan sessiyası da nəzərə alınır.",
            Points = "Qrup və müəllim cədvəli\nBayram və sessiya\nBu günün dərsləri",
            ButtonLabel = "Cədvələ bax", LinkUrl = "/schedule", Tone = SiteTone.Navy, Visual = ServiceVisual.Week, SortOrder = 1
        },
        new()
        {
            Label = "Təqvim", Title = "Cədvəl telefonunun təqvimində", Icon = "fa-regular fa-calendar-plus",
            Text = "Bir dəfə «Təqvimə əlavə et» — Google, Apple və ya Outlook təqvimi dərsləri özü göstərir və cədvəl dəyişəndə "
                   + "özü yenilənir. İstəsən PDF kimi yüklə və ya çap et.",
            Points = "Abunə — özü yenilənir\nA4 PDF\nÇap",
            ButtonLabel = "Təqvimə əlavə et", LinkUrl = "/schedule", Tone = SiteTone.Orange, Visual = ServiceVisual.Calendar, SortOrder = 2
        },
        new()
        {
            Label = "Elanlar", Title = "Universitetin və tələbələrin elanları", Icon = "fa-solid fa-bullhorn",
            Text = "Rəsmi elanlar, imtahan və təqaüd xəbərləri bir lentdədir. İtirdiyin əşyanı, satdığın kitabı və ya yeni "
                   + "dərnəyi isə özün elan et — bütün universitet görsün.",
            Points = "Rəsmi və müəllim elanları\nŞəkilli tələbə elanı",
            ButtonLabel = "Elanlara bax", LinkUrl = "/announcements", Tone = SiteTone.Green, Visual = ServiceVisual.Announcements, SortOrder = 3
        },
        new()
        {
            Label = "Bulud", Title = "Dərs materialları və sərbəst işlər", Icon = "fa-solid fa-cloud",
            Text = "Müəllim PDF materialları və tapşırıqları qrupuna yükləyir. Sən endirirsən, işini son tarixə qədər "
                   + "göndərirsən və balını, rəyini burada görürsən.",
            Points = "PDF materiallar\nSon tarix xatırlatması\nBal və rəy",
            ButtonLabel = "Buluda keç", LinkUrl = "/cloud", Tone = SiteTone.Sky, Visual = ServiceVisual.Cloud, SortOrder = 4
        },
        new()
        {
            Label = "Bildirişlər", Title = "Heç nəyi qaçırma", Icon = "fa-regular fa-bell",
            Text = "Yeni material, qiymət, rəsmi elan və son tarixə 24 saat qalanda xatırlatma — saytda, başlıqdakı zəngdə, "
                   + "istəsən e-poçtla da. Hansı məktubların gələcəyini profildə özün seçirsən.",
            Points = "Saytda zəng\nE-poçt\nSon tarix xatırlatması",
            ButtonLabel = "Qeydiyyatdan keç", LinkUrl = "/register", Tone = SiteTone.Navy, Visual = ServiceVisual.Notifications, SortOrder = 5
        }
    ];

    public static AboutBlock[] About() =>
    [
        new()
        {
            Title = "Cədvəli kim daxil edir?", Icon = "fa-solid fa-building-columns", SortOrder = 1,
            Text = "Qrupların dərs cədvəlini fakültələrin tədris şöbəsi daxil edir və ya Excel faylı ilə yükləyir. "
                   + "Səhv görsən, əlaqə formasında «Cədvəldə səhv» mövzusu ilə yaz."
        },
        new()
        {
            Title = "Üst və alt həftə necə hesablanır?", Icon = "fa-solid fa-arrows-up-down", SortOrder = 2,
            Text = "Həftənin növünü portal semestrin başlanğıc tarixindən hesablayır: həftələr növbə ilə üst və alt olur. "
                   + "Bayramlar, imtahan sessiyası və tətil də nəzərə alınır."
        },
        new()
        {
            Title = "Hesab kimlər üçündür?", Icon = "fa-regular fa-id-card", SortOrder = 3,
            Text = "AZMİU tələbələri və müəllimləri üçün. @azmiu.edu.az e-poçtu ilə qeydiyyat dərhal təsdiqlənir, "
                   + "başqa ünvanla açılan hesabı tədris şöbəsi təsdiqləyir."
        },
        new()
        {
            Title = "Məlumatlar necə qorunur?", Icon = "fa-solid fa-shield-halved", SortOrder = 4,
            Text = "Şifrələr açıq saxlanılmır, iki mərhələli giriş var, elan şəkillərindəki GPS məlumatı silinir. "
                   + "Nə saxladığımız məxfilik siyasətində yazılıb."
        }
    ];

    public static FaqItem[] Faq() =>
    [
        new()
        {
            Question = "Üst və alt həftə nədir?", SortOrder = 1,
            Answer = "Bəzi dərslər hər həftə deyil, növbə ilə keçirilir: bir həftə «üst», növbəti həftə «alt» sayılır. "
                     + "Bu həftənin hansı olduğu ana səhifədə və cədvəlin yuxarısında yazılıb."
        },
        new()
        {
            Question = "Cədvəli telefonumun təqviminə necə əlavə edim?", SortOrder = 2,
            Answer = "Cədvəl səhifəsində qrupunu seç və «Təqvimə əlavə et» düyməsini bas. Abunə olanda cədvəl dəyişikliyi "
                     + "təqvimə özü düşür."
        },
        new()
        {
            Question = "Niyə hesabım «təsdiq gözləyir»?", SortOrder = 3,
            Answer = "@azmiu.edu.az e-poçtu ilə qeydiyyat dərhal təsdiqlənir. Başqa ünvanla açılan hesabda cədvəl və elanlar "
                     + "görünür, bulud və elan yerləşdirmək isə tədris şöbəsi təsdiqləyəndən sonra açılır."
        },
        new()
        {
            Question = "Elanım nə qədər görünəcək?", SortOrder = 4,
            Answer = "Tələbə elanının son gününü özün seçirsən: 1 həftə, 2 həftə, 1 ay və ya 2 ay. Müddət bitəndə elanı "
                     + "«Mənim elanlarım»da uzada bilərsən."
        },
        new()
        {
            Question = "Cədvəldə səhv görürəm — kimə yazım?", SortOrder = 5,
            Answer = "Əlaqə formasında «Cədvəldə səhv» mövzusunu seç və qrupu, günü, paranı göstər — tədris şöbəsi düzəldəcək."
        }
    ];
}
