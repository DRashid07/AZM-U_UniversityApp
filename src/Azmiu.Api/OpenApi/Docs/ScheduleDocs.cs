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
            Description = "Verilən tarixin (default: bu gün, Bakı vaxtı ilə) üst və ya alt həftə olduğunu, həftənin nömrəsini və sərhədlərini qaytarır.",
            Responses = new Dictionary<int, string> { [200] = "Həftə məlumatı qaytarılır." }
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

        map["POST /api/schedule/lessons"] = new()
        {
            Id = "schedule_lesson_create",
            Tag = tag,
            Summary = "Dərsin əlavə edilməsi (admin)",
            Description = "Eyni parada toqquşma yoxlanılır: üst və alt həftə ayrı dərs ola bilər, «hər həftə» isə hər ikisini tutur.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yaradılmış dərs qaytarılır.",
                [400] = "Vaxt aralığı yanlışdır, qrup tapılmadı və ya para artıq doludur."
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
                [400] = "Vaxt aralığı yanlışdır və ya para toqquşur.",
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
    }
}
