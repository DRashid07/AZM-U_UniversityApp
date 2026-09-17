namespace Azmiu.Api.OpenApi;

public static partial class ApiDocCatalog
{
    private static void AddAcademic(Dictionary<string, OperationDoc> map)
    {
        const string tag = ApiTagCatalog.Academic;

        map["GET /api/academic/faculties"] = new()
        {
            Id = "academic_faculties",
            Tag = tag,
            Summary = "Fakültələr və qrupları (public)",
            Description = "Qeydiyyat formasının və admin panelinin əsas siyahısı. Cavab output cache-də saxlanılır və "
                          + "fakültə/qrup dəyişikliyində avtomatik təzələnir.",
            Responses = new Dictionary<int, string> { [200] = "Fakültələr hər birinin qrupları ilə qaytarılır." }
        };

        map["GET /api/academic/groups/{id}"] = new()
        {
            Id = "academic_group",
            Tag = tag,
            Summary = "Bir qrupun məlumatı (public)",
            Responses = new Dictionary<int, string>
            {
                [200] = "Qrup qaytarılır.",
                [404] = "Belə qrup yoxdur."
            }
        };

        map["POST /api/academic/faculties"] = new()
        {
            Id = "academic_faculty_create",
            Tag = tag,
            Summary = "Fakültənin yaradılması (admin)",
            Description = "Produksiyada demo məlumat söndürülü olduğu üçün fakültələr məhz buradan yaradılır — "
                          + "qrup və tələbə qeydiyyatı bundan asılıdır. Ad təkrarı hərf registrindən asılı olmadan yoxlanılır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yaradılmış fakültə qaytarılır.",
                [400] = "Ad qısadır və ya belə fakültə artıq var."
            }
        };

        map["DELETE /api/academic/faculties/{id}"] = new()
        {
            Id = "academic_faculty_delete",
            Tag = tag,
            Summary = "Fakültənin silinməsi (admin)",
            Description = "Qrupları olan fakültə silinmir — əvvəlcə qruplar (və onların cədvəli) silinməlidir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Fakültə silindi.",
                [400] = "Fakültədə qruplar var.",
                [404] = "Fakültə tapılmadı."
            }
        };

        map["POST /api/academic/groups"] = new()
        {
            Id = "academic_group_create",
            Tag = tag,
            Summary = "Qrupun yaradılması (admin)",
            Description = "Qrup kodu böyük hərflərə çevrilir və unikal olmalıdır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yaradılmış qrup qaytarılır.",
                [400] = "Kod boşdur, təkrarlanır və ya fakültə tapılmadı."
            }
        };

        map["DELETE /api/academic/groups/{id}"] = new()
        {
            Id = "academic_group_delete",
            Tag = tag,
            Summary = "Qrupun silinməsi (admin)",
            Description = "Qrupun dərsləri də birlikdə silinir; qrupdakı tələbələrin hesabı qalır, sadəcə qrupsuz olur.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Qrup silindi.",
                [404] = "Qrup tapılmadı."
            }
        };

        map["GET /api/academic/semester"] = new()
        {
            Id = "academic_semester_get",
            Tag = tag,
            Summary = "Semestr ayarları (public)",
            Description = "Semestrin adı, başlama tarixi və ilk həftənin növü — üst/alt həftə hesablaması bunlara əsaslanır.",
            Responses = new Dictionary<int, string> { [200] = "Ayarlar qaytarılır." }
        };

        map["PUT /api/academic/semester"] = new()
        {
            Id = "academic_semester_update",
            Tag = tag,
            Summary = "Semestr ayarlarının dəyişdirilməsi (admin)",
            Description = "Dəyişiklik bütün qrupların həftə hesablamasını dərhal dəyişir və cədvəl keşini təzələyir.",
            Responses = new Dictionary<int, string> { [200] = "Yenilənmiş ayarlar qaytarılır." }
        };
    }
}
