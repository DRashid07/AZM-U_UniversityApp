namespace Azmiu.Api.OpenApi;

public static partial class ApiDocCatalog
{
    private static void AddSchedule(Dictionary<string, OperationDoc> map)
    {
        const string tag = ApiTagCatalog.Schedule;

        map["GET /api/schedule/week"] = new()
        {
            Id = "schedule_week",
            Tag = tag,
            Summary = "Həftə məlumatı (public)",
            Description = "Verilən tarixin (default: bu gün, Bakı vaxtı ilə) üst və ya alt həftə olduğunu, həftənin nömrəsini və sərhədlərini, "
                          + "semestrdəki yerini (`phase`: dərslər başlamayıb / tədris / imtahan sessiyası / tətil) və bu və gələn həftəyə "
                          + "düşən bayram günlərini qaytarır.",
            Responses = new Dictionary<int, string> { [200] = "Həftə məlumatı qaytarılır." }
        };

        map["GET /api/schedule/mine"] = new()
        {
            Id = "schedule_mine",
            Tag = tag,
            Summary = "Müəllimin öz cədvəli (müəllim)",
            Description = "Admin cədvəldə müəllim hesabını seçdiyi bütün dərslər, hər biri qrup kodu ilə. Şəxsi olduğu üçün keşlənmir.",
            Responses = new Dictionary<int, string> { [200] = "Cədvəl qaytarılır." }
        };

        map["GET /api/schedule/groups/{groupId}"] = new()
        {
            Id = "schedule_group",
            Tag = tag,
            Summary = "Qrupun həftəlik cədvəli (public)",
            Description = "Qrupun bütün dərsləri gün və para sırası ilə, seçilmiş tarixin həftə məlumatı ilə birlikdə qaytarılır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Cədvəl qaytarılır.",
                [404] = "Qrup tapılmadı."
            }
        };

        map["POST /api/schedule/import"] = new()
        {
            Id = "schedule_import",
            Tag = tag,
            Summary = "Cədvəlin fayldan idxalı (admin)",
            Description = "multipart: `file` (.xlsx və ya UTF-8 CSV, ≤ 2 MB, ≤ 5000 sətir), `mode` (`Merge` — əlavə et, `ReplaceGroups` — fayldakı "
                          + "qrupların cədvəlini əvəz et), `apply`. Sütunlar: Qrup, Gün, Para, Başlayır, Bitir, Fənn, Növ, Həftə, Müəllim, Müəllim e-poçtu, Otaq, Fakültə, Kurs "
                          + "(ixrac faylı ilə eyni). Portalda olmayan qrup «Fakültə» və «Kurs» doldurulanda yaradılır (`newGroups`). Eyni vaxtda eyni otaq "
                          + "və ya müəllim başqa qrupda olan sətir xəta sayılır (axın mühazirəsi istisnadır). `apply=false` yalnız yoxlayır; xəta olan "
                          + "sətirlər nömrəsi ilə qaytarılır və heç nə yazılmır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yoxlamanın və ya idxalın nəticəsi (xətalar da buradadır).",
                [400] = "Fayl oxunmadı, boşdur və ya vacib sütun yoxdur."
            }
        };

        map["GET /api/schedule/export"] = new()
        {
            Id = "schedule_export",
            Tag = tag,
            Summary = "Cədvəlin ixracı (admin)",
            Description = "Bütün cədvəl və ya bir qrup (`groupId`), .xlsx (standart) və ya `format=csv`. Fayl idxal formatındadır — düzəldib geri yükləmək olur; "
                          + "Excel faylında sütunların izahı ikinci vərəqdədir.",
            Responses = new Dictionary<int, string> { [200] = "Fayl." }
        };

        map["POST /api/schedule/copy"] = new()
        {
            Id = "schedule_copy",
            Tag = tag,
            Summary = "Cədvəlin başqa qruplara köçürülməsi (admin)",
            Description = "Mənbə qrupun bütün dərsləri (müəllim hesabı ilə birlikdə) hədəf qruplara köçür. `replace=false` olanda toqquşan para varsa "
                          + "heç nə köçmür; `replace=true` hədəf qrupların köhnə cədvəlini silir. Köçürülən dərsin otağı və ya müəllimi başqa qrupda "
                          + "məşğuldursa, heç nə köçmür.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Köçürülən və silinən dərslərin sayı.",
                [400] = "Hədəf seçilməyib, mənbə boşdur, paralar və ya otaq/müəllim toqquşur.",
                [404] = "Mənbə qrup tapılmadı."
            }
        };

        map["POST /api/schedule/lessons"] = new()
        {
            Id = "schedule_lesson_create",
            Tag = tag,
            Summary = "Dərsin əlavə edilməsi (admin)",
            Description = "Eyni parada toqquşma yoxlanılır: üst və alt həftə ayrı dərs ola bilər, «hər həftə» isə hər ikisini tutur. "
                          + "`teacherId` dərsi müəllim hesabına bağlayır (dərs onun öz cədvəlində görünür). Eyni vaxtda eyni otaq və ya eyni müəllim "
                          + "başqa qrupun dərsində ola bilməz; istisna axındır — fənn, müəllim və otaq eyni yazılıbsa, mühazirə bir neçə qrupa birlikdə keçirilir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yaradılmış dərs qaytarılır.",
                [400] = "Vaxt aralığı yanlışdır, qrup və ya müəllim hesabı tapılmadı, para artıq doludur, ya da otaq/müəllim məşğuldur."
            }
        };

        map["PUT /api/schedule/lessons/{id}"] = new()
        {
            Id = "schedule_lesson_update",
            Tag = tag,
            Summary = "Dərsin dəyişdirilməsi (admin)",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş dərs qaytarılır.",
                [400] = "Vaxt aralığı yanlışdır, para toqquşur və ya otaq/müəllim məşğuldur.",
                [404] = "Dərs tapılmadı."
            }
        };

        map["DELETE /api/schedule/lessons/{id}"] = new()
        {
            Id = "schedule_lesson_delete",
            Tag = tag,
            Summary = "Dərsin silinməsi (admin)",
            Responses = new Dictionary<int, string>
            {
                [200] = "Dərs silindi.",
                [404] = "Dərs tapılmadı."
            }
        };

        map["GET /api/schedule/conflicts"] = new()
        {
            Id = "schedule_conflicts",
            Tag = tag,
            Summary = "Otaq və müəllim toqquşmaları (admin)",
            Description = "Cədvəldə artıq olan toqquşmalar — yoxlama əlavə olunmazdan əvvəl daxil edilmiş dərslər üçün. Hər cüt bir dəfə: "
                          + "`kind` (`room` və ya `teacher`), toqquşan otaq/müəllim və iki dərsin qısa təsviri. Axın mühazirəsi toqquşma sayılmır.",
            Responses = new Dictionary<int, string> { [200] = "Toqquşmaların siyahısı (boş ola bilər)." }
        };

        map["GET /api/schedule/groups/{groupId}/ical"] = new()
        {
            Id = "schedule_group_ical",
            Tag = tag,
            Summary = "Qrupun cədvəli təqvim faylı kimi (public)",
            Description = "iCalendar (.ics, RFC 5545): hər dərs semestr boyu təkrarlanan hadisədir — «hər həftə» dərsi həftəlik, üst/alt həftə dərsi "
                          + "iki həftədən bir. Bayram günləri dərsdən çıxarılır və ayrıca göstərilir, imtahan sessiyası da əlavə olunur. Qrup cədvəli "
                          + "açıq olduğu üçün Google, Apple və Outlook təqvimi bu ünvana abunə ola bilər (Web: `/calendar/groups/{id}.ics`).",
            Responses = new Dictionary<int, string>
            {
                [200] = "`text/calendar` faylı.",
                [404] = "Qrup tapılmadı."
            }
        };

        map["GET /api/schedule/groups/{groupId}/pdf"] = new()
        {
            Id = "schedule_group_pdf",
            Tag = tag,
            Summary = "Qrupun cədvəli PDF kimi (public)",
            Description = "A4, albom istiqaməti, çap üçün. `week=ust` və ya `week=alt` yalnız o həftəni göstərir, boşdursa hər ikisini.",
            Responses = new Dictionary<int, string>
            {
                [200] = "`application/pdf` faylı.",
                [404] = "Qrup tapılmadı."
            }
        };

        map["GET /api/schedule/mine/ical"] = new()
        {
            Id = "schedule_mine_ical",
            Tag = tag,
            Summary = "Müəllimin öz cədvəli təqvim faylı kimi (müəllim)",
            Description = "Qrup təqvimi ilə eyni formatda; axın mühazirəsi (eyni vaxt, fənn və otaq) bir hadisəyə birləşir. Şəxsi olduğu üçün "
                          + "abunə ünvanı yoxdur və keşlənmir.",
            Responses = new Dictionary<int, string> { [200] = "`text/calendar` faylı." }
        };

        map["GET /api/schedule/mine/pdf"] = new()
        {
            Id = "schedule_mine_pdf",
            Tag = tag,
            Summary = "Müəllimin öz cədvəli PDF kimi (müəllim)",
            Description = "Hər dərsdə qrup kodları göstərilir; `week=ust|alt` bir həftəni seçir.",
            Responses = new Dictionary<int, string> { [200] = "`application/pdf` faylı." }
        };
    }
}
