namespace Azmiu.Api.OpenApi;

public static partial class ApiDocCatalog
{
    private static void AddAnnouncements(Dictionary<string, OperationDoc> map)
    {
        const string tag = ApiTagCatalog.Announcements;

        map["GET /api/announcements"] = new()
        {
            Id = "announcements_list",
            Tag = tag,
            Summary = "Elanların siyahısı (public)",
            Description = "Mənbə, kateqoriya və axtarışa görə süzülür; sancaqlanmış elanlar həmişə öndədir. "
                          + "`source=University` universitet lentidir — rəsmi və müəllim elanlarını birlikdə qaytarır. "
                          + "`mine=true` yalnız daxil olmuş istifadəçi üçün işləyir və müddəti bitmiş öz elanlarını da qaytarır. Müddəti bitmiş elanlar "
                          + "lentdə görünmür; `includeExpired=true` bunları yalnız adminə göstərir. Səhifə ölçüsü ən çox 50-dir.",
            Responses = new Dictionary<int, string> { [200] = "Səhifələnmiş elan siyahısı." }
        };

        map["GET /api/announcements/overview"] = new()
        {
            Id = "announcements_overview",
            Tag = tag,
            Summary = "Ana səhifə üçün icmal (public)",
            Description = "Karusel üçün son rəsmi elanlar və qısa statistika.",
            Responses = new Dictionary<int, string> { [200] = "İcmal qaytarılır." }
        };

        map["GET /api/announcements/{id}"] = new()
        {
            Id = "announcement_get",
            Tag = tag,
            Summary = "Bir elan (public)",
            Responses = new Dictionary<int, string>
            {
                [200] = "Elan qaytarılır; `canDelete` sorğunu göndərənin silmə hüququnu bildirir.",
                [404] = "Elan tapılmadı və ya müddəti bitib (müddəti bitmiş elanı yalnız müəllif və admin açır)."
            }
        };

        map["GET /api/announcements/slug/{slug}"] = new()
        {
            Id = "announcement_get_by_slug",
            Tag = tag,
            Summary = "Bir elan — kanonik ünvanla (public)",
            Description = "Slug elan yaradılanda başlıqdan verilir və başlıq redaktə olunanda dəyişmir, ona görə paylaşılmış link qırılmır. "
                          + "Köhnə `/api/announcements/{id}` ünvanı da işləyir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Elan qaytarılır.",
                [404] = "Bu slug ilə elan yoxdur və ya müddəti bitib."
            }
        };

        map["POST /api/announcements"] = new()
        {
            Id = "announcement_create",
            Tag = tag,
            Summary = "Elanın yaradılması",
            Description = "Tələbə gündə ən çox 5 elan yerləşdirə bilər və yalnız tələbə kateqoriyalarını seçə bilər; "
                          + "rəsmi elanı yalnız admin yarada bilir. Müəllimin elanı həmişə «Müəllim elanı»dır (`source=Teacher`): "
                          + "universitet kateqoriyaları ilə, universitet lentində. `expiresOn` — elanın göstərildiyi son gün (Bakı vaxtı, daxil): tələbə elanında "
                          + "boşdursa 30 gün, ən çox 60 gün; rəsmi və müəllim elanında boşdursa müddətsizdir, ən çox bir il. Müddəti bitmiş tələbə "
                          + "elanı 30 gün sonra şəkli ilə birlikdə silinir. `social` rate limit siyasəti tətbiq olunur.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yaradılmış elan qaytarılır.",
                [400] = "Kateqoriya uyğun deyil, son gün yanlışdır və ya gündəlik limit aşılıb."
            }
        };

        map["PUT /api/announcements/{id}"] = new()
        {
            Id = "announcement_update",
            Tag = tag,
            Summary = "Elanın redaktəsi",
            Description = "Müəllif və admin redaktə edir; elanın növü (rəsmi / müəllim / tələbə) dəyişmir, kateqoriya ona uyğun olmalıdır. "
                          + "Elanda «redaktə olunub» tarixi göstərilir; admin başqasının elanını dəyişəndə audit jurnalına yazılır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş elan.",
                [400] = "Kateqoriya uyğun deyil və ya fakültə tapılmadı.",
                [403] = "Elan sizin deyil.",
                [404] = "Elan tapılmadı."
            }
        };

        map["POST /api/announcements/{id}/report"] = new()
        {
            Id = "announcement_report",
            Tag = tag,
            Summary = "Elanın şikayət edilməsi",
            Description = "Səbəb (`Spam`, `Advertising`, `Offensive`, `PersonalData`, `Other`) və istəyə bağlı şərh. Bir istifadəçi bir elanı bir dəfə "
                          + "şikayət edir, öz elanını şikayət etmir; təsdiq gözləyən hesab şikayət edə bilmir. Adminlərə bildiriş gedir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Şikayət qeydə alındı.",
                [400] = "Artıq şikayət edilib və ya öz elanınızdır.",
                [403] = "Hesab təsdiq gözləyir.",
                [404] = "Elan tapılmadı."
            }
        };

        map["DELETE /api/announcements/{id}"] = new()
        {
            Id = "announcement_delete",
            Tag = tag,
            Summary = "Elanın silinməsi",
            Description = "Tələbə yalnız öz elanını silə bilər; admin istənilən elanı silir və bu, audit jurnalına düşür.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Elan silindi.",
                [403] = "Yalnız öz elanınızı silə bilərsiniz.",
                [404] = "Elan tapılmadı."
            }
        };

        map["POST /api/announcements/{id}/pin"] = new()
        {
            Id = "announcement_toggle_pin",
            Tag = tag,
            Summary = "Elanın sancaqlanması (admin)",
            Description = "Açar kimi işləyir: sancaqlanmışdırsa götürür, deyilsə sancaqlayır. Cavab yeni vəziyyətdir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yeni sancaq vəziyyəti (`true`/`false`).",
                [404] = "Elan tapılmadı."
            }
        };

        map["PUT /api/announcements/{id}/image"] = new()
        {
            Id = "announcement_image_set",
            Tag = tag,
            Summary = "Elanın şəkli",
            Description = "multipart: `file` — JPEG, PNG və ya WebP, ən çox 5 MB, bir şəkil (köhnəsi əvəz olunur). Fayl imzası yoxlanılır, "
                          + "EXIF/XMP/mətn blokları (GPS koordinatı, cihaz, vaxt) silinir; JPEG-də yalnız istiqamət saxlanılır. Hər yükləmədə fayl "
                          + "yeni ad alır — `imageVersion` dəyişir, köhnə keş işləmir. Müəllif və admin dəyişə bilər.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş elan.",
                [400] = "Şəkil seçilməyib, növü və ya ölçüsü uyğun deyil.",
                [403] = "Elan sizin deyil.",
                [404] = "Elan tapılmadı."
            }
        };

        map["DELETE /api/announcements/{id}/image"] = new()
        {
            Id = "announcement_image_remove",
            Tag = tag,
            Summary = "Elanın şəklinin silinməsi",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş elan (şəkilsiz).",
                [403] = "Elan sizin deyil.",
                [404] = "Elan tapılmadı."
            }
        };

        map["GET /api/announcements/{id}/image"] = new()
        {
            Id = "announcement_image_get",
            Tag = tag,
            Summary = "Elanın şəkli (public)",
            Description = "Açıq elanın şəkli hamıya verilir və keşlənir — link önizləməsi (`og:image`) də bunu işlədir. Müddəti bitmiş elanın "
                          + "şəklini yalnız müəllif və admin açır (`private, no-store`).",
            Responses = new Dictionary<int, string>
            {
                [200] = "Şəkil.",
                [404] = "Elanın şəkli yoxdur və ya elanı görmək icazəniz yoxdur."
            }
        };
    }
}
