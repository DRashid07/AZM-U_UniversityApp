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
            Description = "Mənbə (rəsmi/tələbə), kateqoriya və axtarışa görə süzülür; sancaqlanmış elanlar həmişə öndədir. "
                          + "`mine=true` yalnız daxil olmuş istifadəçi üçün işləyir. Səhifə ölçüsü ən çox 50-dir.",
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
                [404] = "Elan tapılmadı."
            }
        };

        map["POST /api/announcements"] = new()
        {
            Id = "announcement_create",
            Tag = tag,
            Summary = "Elanın yaradılması",
            Description = "Tələbə gündə ən çox 5 elan yerləşdirə bilər və yalnız tələbə kateqoriyalarını seçə bilər; "
                          + "rəsmi elanı yalnız admin yarada bilir. `social` rate limit siyasəti tətbiq olunur.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yaradılmış elan qaytarılır.",
                [400] = "Kateqoriya uyğun deyil və ya gündəlik limit aşılıb."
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
    }
}
