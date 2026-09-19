namespace Azmiu.Api.OpenApi;

public static partial class ApiDocCatalog
{
    private static void AddSiteContent(Dictionary<string, OperationDoc> map)
    {
        const string tag = ApiTagCatalog.SiteContent;

        map["GET /api/site-content/home"] = new()
        {
            Id = "site_content_home",
            Tag = tag,
            Summary = "Ana səhifənin məzmunu (public)",
            Description = "Hero, «Xidmətlər», «Haqqımızda», rəylər, FAQ və aşağı çağırışın mətnləri, yalnız aktiv elementlər sırası ilə, "
                          + "üstəgəl bazadan sayılan rəqəmlər (fakültə, qrup, tələbə, aktiv elan). Anonim sorğu keşlənir (`site-content` teqi, "
                          + "standart 300 s); admin dəyişiklik edəndə teq silinir.",
            Responses = new Dictionary<int, string> { [200] = "Ana səhifənin məzmunu." }
        };

        map["GET /api/site-content"] = new()
        {
            Id = "site_content_get",
            Tag = tag,
            Summary = "Redaktə üçün bütün məzmun (admin)",
            Description = "Mətnlər və dörd siyahı — gizlədilmiş (`isActive: false`) elementlər də.",
            Responses = new Dictionary<int, string> { [200] = "Bütün məzmun." }
        };

        map["PUT /api/site-content/texts"] = new()
        {
            Id = "site_content_texts_save",
            Tag = tag,
            Summary = "Mətnlərin yadda saxlanması (admin)",
            Description = "Hero, bölmə başlıqları və aşağı çağırış. Vurğulanan söz başlıqda varsa rəngli yazılır. "
                          + "Dəyişən açarlar audit jurnalına yazılır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Saxlanıldı.",
                [400] = "Məcburi sahə boşdur və ya mətn çox uzundur."
            }
        };

        AddCollection(map, tag, "services", "service", "Xidmət kartı",
            "Qısa ad, başlıq, mətn, ən çox 3 nişan (sətirbəsətir), düymə yazısı, link (`/schedule` və ya `https://…`), "
            + "Font Awesome ikonu, rəng (`tone`: 0 tünd göy, 1 narıncı, 2 yaşıl, 3 açıq göy) və dekorativ ekran (`visual`).");
        AddCollection(map, tag, "about", "about", "«Haqqımızda» bloku",
            "Başlıq, mətn və Font Awesome ikonu.");
        AddCollection(map, tag, "testimonials", "testimonial", "Rəy",
            "Adı, vəzifəsi (məs. «İT-26-1 qrupunun tələbəsi») və mətni. Əvvəlcədən doldurulmur — bölmə real rəy əlavə olunanda görünür.");
        AddCollection(map, tag, "faq", "faq", "FAQ sualı",
            "Sual və cavab (düz mətn). Ətraflı, linkli cavablar /faq səhifəsindədir.");
    }

    private static void AddCollection(Dictionary<string, OperationDoc> map, string tag, string path, string id, string name, string fields)
    {
        map[$"POST /api/site-content/{path}"] = new()
        {
            Id = $"site_content_{id}_create",
            Tag = tag,
            Summary = $"{name}: yeni (admin)",
            Description = fields + " `sortOrder` kiçikdən böyüyə sıralayır, `isActive: false` elementi ana səhifədən gizlədir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yaradılan element.",
                [400] = "Sahələr düzgün doldurulmayıb."
            }
        };

        map[$"PUT /api/site-content/{path}/{{id}}"] = new()
        {
            Id = $"site_content_{id}_update",
            Tag = tag,
            Summary = $"{name}: redaktə (admin)",
            Description = "Gövdədəki id nəzərə alınmır — element marşrutdakı id ilə seçilir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş element.",
                [400] = "Sahələr düzgün doldurulmayıb.",
                [404] = "Element tapılmadı."
            }
        };

        map[$"DELETE /api/site-content/{path}/{{id}}"] = new()
        {
            Id = $"site_content_{id}_delete",
            Tag = tag,
            Summary = $"{name}: silinmə (admin)",
            Description = "Silmək əvəzinə gizlətmək üçün `isActive: false` ilə redaktə edin.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Silindi.",
                [404] = "Element tapılmadı."
            }
        };
    }
}
