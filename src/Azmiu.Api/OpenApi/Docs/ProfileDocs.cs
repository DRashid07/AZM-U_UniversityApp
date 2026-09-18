namespace Azmiu.Api.OpenApi;

public static partial class ApiDocCatalog
{
    private static void AddProfile(Dictionary<string, OperationDoc> map)
    {
        const string tag = ApiTagCatalog.Profile;

        map["GET /api/profile"] = new()
        {
            Id = "profile_get",
            Tag = tag,
            Summary = "Profil",
            Description = "Ad, e-poçt, telefon, rollar, qrup (fakültə və kursu ilə), hesabın təsdiq vəziyyəti, bildiriş məktubları seçimi "
                          + "və gözləyən qrup dəyişmə sorğusu.",
            Responses = new Dictionary<int, string> { [200] = "Profil qaytarılır." }
        };

        map["PUT /api/profile"] = new()
        {
            Id = "profile_update",
            Tag = tag,
            Summary = "Ad, telefon və bildiriş seçimi",
            Description = "Telefon Azərbaycan formatında yoxlanılır və `+994XXXXXXXXX` kimi saxlanılır. `emailNotifications=false` "
                          + "tapşırıq, qiymət və elan məktublarını söndürür; təhlükəsizlik məktubları (şifrə, e-poçt, blok) yenə gedir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş profil.",
                [400] = "Ad qısadır və ya telefon formatı yanlışdır."
            }
        };

        map["POST /api/profile/password"] = new()
        {
            Id = "profile_password",
            Tag = tag,
            Summary = "Şifrənin dəyişdirilməsi",
            Description = "Cari şifrə tələb olunur; yanlış şifrə girişdəki kimi sayılır (5 səhv — 15 dəqiqəlik kilid). Uğurda bütün "
                          + "refresh tokenlər ləğv edilir və cari sessiya üçün yeni tokenlər qaytarılır, sahibinə məktub gedir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Cari sessiya üçün yeni tokenlər.",
                [400] = "Cari şifrə yanlışdır, yeni şifrə siyasətə uyğun deyil və ya cari ilə eynidir."
            }
        };

        map["POST /api/profile/email"] = new()
        {
            Id = "profile_email",
            Tag = tag,
            Summary = "E-poçt dəyişikliyi (təsdiq linki)",
            Description = "Şifrə tələb olunur. Yeni ünvana təsdiq linki, köhnəsinə xəbərdarlıq gedir; ünvan link açılana qədər dəyişmir. "
                          + "Yeni ünvan başqa hesabda olsa da cavab eynidir — link sadəcə getmir (hesabların varlığı bilinməsin).",
            Responses = new Dictionary<int, string>
            {
                [200] = "Link göndərildi (və ya ünvan məşğuldur).",
                [400] = "Şifrə yanlışdır və ya ünvan cari ünvandır."
            }
        };

        map["DELETE /api/profile"] = new()
        {
            Id = "profile_delete",
            Tag = tag,
            Summary = "Hesabın silinməsi",
            Description = "Şifrə və `confirmation: \"SİL\"` tələb olunur. Elanlar, sərbəst işlər (faylları ilə), bildirişlər və sessiyalar silinir. "
                          + "Admin hesabı və buludda fənni olan müəllim bu yolla silinmir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Hesab silindi.",
                [400] = "Təsdiq sözü və ya şifrə yanlışdır, admin hesabıdır və ya müəllimin fənləri var."
            }
        };

        map["POST /api/profile/group-request"] = new()
        {
            Id = "profile_group_request",
            Tag = tag,
            Summary = "Qrup dəyişmə sorğusu (tələbə)",
            Description = "Tələbə yeni qrupu seçir, admin təsdiq edəndə keçir (başqa qrupun buluduna icazəsiz baxılmasın). Eyni anda bir "
                          + "gözləyən sorğu olur. Qrupsuz tələbə sorğu yox, `PUT /api/Auth/me/group` ilə birbaşa seçir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Sorğu yaradıldı.",
                [400] = "Hesab təsdiq gözləyir, qrup eynidir/tapılmadı və ya gözləyən sorğu var."
            }
        };

        map["DELETE /api/profile/group-request"] = new()
        {
            Id = "profile_group_request_cancel",
            Tag = tag,
            Summary = "Qrup sorğusunun ləğvi",
            Responses = new Dictionary<int, string>
            {
                [200] = "Sorğu ləğv edildi.",
                [404] = "Gözləyən sorğu yoxdur."
            }
        };

        map["GET /api/notifications"] = new()
        {
            Id = "notifications_list",
            Tag = ApiTagCatalog.Notifications,
            Summary = "Bildirişlər",
            Description = "Yeniləri əvvəldə, `limit` (ən çox 100) və `offset` ilə. Cavabda oxunmamışların sayı və davamının olub-olmadığı var. "
                          + "Oxunmuş bildirişlər 90 gündən sonra silinir.",
            Responses = new Dictionary<int, string> { [200] = "Bildirişlər qaytarılır." }
        };

        map["GET /api/notifications/unread-count"] = new()
        {
            Id = "notifications_unread",
            Tag = ApiTagCatalog.Notifications,
            Summary = "Oxunmamışların sayı",
            Description = "Başlıqdakı zəng üçün — hər səhifədə soruşulur.",
            Responses = new Dictionary<int, string> { [200] = "Say qaytarılır." }
        };

        map["POST /api/notifications/{id}/read"] = new()
        {
            Id = "notifications_read",
            Tag = ApiTagCatalog.Notifications,
            Summary = "Bildirişi oxunmuş et",
            Description = "Başqasının bildirişinə toxunmur. Cavab oxunmamışların yeni sayıdır.",
            Responses = new Dictionary<int, string> { [200] = "Oxunmamışların sayı." }
        };

        map["POST /api/notifications/read-all"] = new()
        {
            Id = "notifications_read_all",
            Tag = ApiTagCatalog.Notifications,
            Summary = "Hamısını oxunmuş et",
            Responses = new Dictionary<int, string> { [204] = "Hamısı oxunmuş sayıldı." }
        };
    }
}
