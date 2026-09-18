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
            Description = "Qrupun dərsləri, bulud fənləri, materialları, tapşırıqları və tələbələrin göndərdiyi işlər də "
                          + "birlikdə silinir (fayllar anbardan da). Tələbələrin hesabı qalır, qrupsuz olur və "
                          + "`PUT /api/Auth/me/group` ilə özləri yeni qrup seçir. Əvvəlcə `usage` ilə nələrin gedəcəyinə baxın.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Qrup silindi.",
                [404] = "Qrup tapılmadı."
            }
        };

        map["PUT /api/academic/faculties/{id}"] = new()
        {
            Id = "academic_faculty_update",
            Tag = tag,
            Summary = "Fakültənin adının dəyişdirilməsi (admin)",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş fakültə.",
                [400] = "Ad qısadır və ya belə fakültə var.",
                [404] = "Fakültə tapılmadı."
            }
        };

        map["PUT /api/academic/groups/{id}"] = new()
        {
            Id = "academic_group_update",
            Tag = tag,
            Summary = "Qrupun dəyişdirilməsi (admin)",
            Description = "Kod, kurs və fakültə dəyişir; tələbələr, cədvəl və bulud qrupla qalır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş qrup.",
                [400] = "Kod təkrarlanır, kurs 1–6 deyil və ya fakültə tapılmadı.",
                [404] = "Qrup tapılmadı."
            }
        };

        map["POST /api/academic/groups/advance-course"] = new()
        {
            Id = "academic_groups_advance",
            Tag = tag,
            Summary = "Yeni tədris ili: kursların artırılması (admin)",
            Description = "Hər qrupun kursu bir vahid artır, qrupun kodu və tələbələri qalır. 6-cı kursda olan qruplar dəyişmir və cavabda sadalanır.",
            Responses = new Dictionary<int, string> { [200] = "Neçə qrupun keçdiyi və son kursda qalanlar." }
        };

        map["GET /api/academic/groups/{id}/usage"] = new()
        {
            Id = "academic_group_usage",
            Tag = tag,
            Summary = "Qrup silinsə nə gedəcək (admin)",
            Description = "Silmə təsdiqi üçün: dərslərin, tələbələrin, fənlərin, materialların, tapşırıqların və göndərilmiş işlərin sayı.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Saylar qaytarılır.",
                [404] = "Qrup tapılmadı."
            }
        };

        map["GET /api/academic/semester"] = new()
        {
            Id = "academic_semester_get",
            Tag = tag,
            Summary = "Semestr ayarları (public)",
            Description = "Semestrin adı, başlama və son dərs günü, ilk həftənin növü və (varsa) imtahan sessiyası — "
                          + "üst/alt həftə və «bu günün dərsləri» bunlara əsaslanır. Son gün saxlanılmayıbsa standart 15 həftə sayılır.",
            Responses = new Dictionary<int, string> { [200] = "Ayarlar qaytarılır." }
        };

        map["PUT /api/academic/semester"] = new()
        {
            Id = "academic_semester_update",
            Tag = tag,
            Summary = "Semestr ayarlarının dəyişdirilməsi (admin)",
            Description = "Son gün başlanğıcdan sonra olmalı, semestr ən çox 30 həftə, imtahan sessiyası isə dərslər bitəndən "
                          + "sonra olmalıdır. Dəyişiklik bütün qrupların həftə hesablamasını dərhal dəyişir və cədvəl keşini təzələyir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş ayarlar qaytarılır.",
                [400] = "Tarixlər uyğun deyil."
            }
        };

        map["GET /api/academic/holidays"] = new()
        {
            Id = "academic_holidays",
            Tag = tag,
            Summary = "Bayram və qeyri-iş günləri (public)",
            Description = "Dərs keçirilməyən günlər tarix sırası ilə. Həftə məlumatı (`/api/schedule/week`) bu və gələn həftəyə düşənləri özü də qaytarır.",
            Responses = new Dictionary<int, string> { [200] = "Siyahı qaytarılır." }
        };

        map["POST /api/academic/holidays"] = new()
        {
            Id = "academic_holiday_create",
            Tag = tag,
            Summary = "Bayram gününün əlavə edilməsi (admin)",
            Description = "Bir gün və ya aralıq (ən çox 31 gün). Dini bayramların və köçürülmüş iş günlərinin tarixi hər il dəyişdiyi "
                          + "üçün avtomatik doldurulmur. Mövcud qeydlə üst-üstə düşən aralıq qəbul edilmir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yaradılmış qeyd qaytarılır.",
                [400] = "Tarixlər yanlışdır və ya başqa qeydlə üst-üstə düşür."
            }
        };

        map["DELETE /api/academic/holidays/{id}"] = new()
        {
            Id = "academic_holiday_delete",
            Tag = tag,
            Summary = "Bayram gününün silinməsi (admin)",
            Responses = new Dictionary<int, string>
            {
                [200] = "Qeyd silindi.",
                [404] = "Qeyd tapılmadı."
            }
        };
    }
}
