namespace Azmiu.Api.OpenApi;

public static partial class ApiDocCatalog
{
    private static void AddCloud(Dictionary<string, OperationDoc> map)
    {
        const string tag = ApiTagCatalog.Cloud;

        map["GET /api/cloud/courses"] = new()
        {
            Id = "cloud_courses",
            Tag = tag,
            Summary = "Fənlərin siyahısı",
            Description = "Müəllim öz fənlərini, tələbə isə qrupunun fənlərini görür. `pendingCount` müəllim üçün yoxlanmamış "
                          + "işlərin, tələbə üçün isə son tarixi keçməmiş və hələ göndərilməmiş tapşırıqların sayıdır.",
            Responses = new Dictionary<int, string> { [200] = "Fənlər qaytarılır (rola görə fərqli siyahı)." }
        };

        map["GET /api/cloud/courses/{id}"] = new()
        {
            Id = "cloud_course",
            Tag = tag,
            Summary = "Fənnin materialları və tapşırıqları",
            Description = "Tələbəyə həm də öz göndərdiyi iş (`mySubmission`) qaytarılır. Başqa qrupun fənni 404 verir — "
                          + "fənnin mövcudluğu bilinməsin deyə 403 yerinə 404 qaytarılır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Fənn, materiallar və tapşırıqlar.",
                [404] = "Fənn yoxdur və ya sizə açıq deyil."
            }
        };

        map["POST /api/cloud/courses"] = new()
        {
            Id = "cloud_course_create",
            Tag = tag,
            Summary = "Fənnin açılması (müəllim)",
            Description = "Müəllim qrup üzrə fənn açır. Bir müəllimin eyni qrupda eyni adlı iki fənni ola bilməz "
                          + "(ad müqayisəsi hərf registrindən asılı deyil).",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yaradılmış fənn.",
                [400] = "Ad qısadır, qrup yoxdur və ya belə fənn artıq var."
            }
        };

        map["PUT /api/cloud/courses/{id}"] = new()
        {
            Id = "cloud_course_update",
            Tag = tag,
            Summary = "Fənnin adının dəyişdirilməsi (müəllim)",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş fənn.",
                [400] = "Ad qısadır və ya bu qrupda həmin adda fənn var.",
                [403] = "Fənn sizin deyil.",
                [404] = "Fənn tapılmadı."
            }
        };

        map["PUT /api/cloud/materials/{id}"] = new()
        {
            Id = "cloud_material_update",
            Tag = tag,
            Summary = "Materialın başlığının dəyişdirilməsi (müəllim)",
            Description = "Fayl dəyişmir — başqa fayl üçün materialı silib yenisini yükləyin.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş material.",
                [403] = "Material sizin fənninizdə deyil.",
                [404] = "Material tapılmadı."
            }
        };

        map["PUT /api/cloud/assignments/{id}"] = new()
        {
            Id = "cloud_assignment_update",
            Tag = tag,
            Summary = "Tapşırığın dəyişdirilməsi və son tarixin uzadılması (müəllim)",
            Description = "Başlıq, izah və son tarix. Yeni son tarix gələcəkdə olmalıdır — keçmiş tapşırığı da uzatmaq olur (yoxlanmış işlər dəyişmir). "
                          + "Tarix dəyişəndə qrupun tələbələrinə bildiriş və məktub gedir, «24 saat qaldı» xatırlatması yeni tarix üçün yenidən işləyir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş tapşırıq.",
                [400] = "Başlıq qısadır və ya son tarix keçmişdədir.",
                [403] = "Tapşırıq sizin fənninizdə deyil.",
                [404] = "Tapşırıq tapılmadı."
            }
        };

        map["DELETE /api/cloud/courses/{id}"] = new()
        {
            Id = "cloud_course_delete",
            Tag = tag,
            Summary = "Fənnin silinməsi (müəllim)",
            Description = "Fənnlə birlikdə materiallar, tapşırıqlar, göndərilmiş işlər və onların faylları da silinir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Silindi.",
                [403] = "Fənn başqa müəllimindir.",
                [404] = "Fənn tapılmadı."
            }
        };

        map["POST /api/cloud/courses/{id}/materials"] = new()
        {
            Id = "cloud_material_upload",
            Tag = tag,
            Summary = "Dərs materialının yüklənməsi (müəllim)",
            Description = "`multipart/form-data`: `file` və könüllü `title`. Yalnız PDF qəbul olunur (ən çox 50 MB) — "
                          + "uzantı ilə yanaşı faylın ilk baytları da yoxlanılır, content type isə serverdə təyin edilir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yüklənmiş material.",
                [400] = "Fayl yoxdur, formatı yanlışdır və ya həddi aşır.",
                [403] = "Fənn başqa müəllimindir."
            }
        };

        map["DELETE /api/cloud/materials/{id}"] = new()
        {
            Id = "cloud_material_delete",
            Tag = tag,
            Summary = "Materialın silinməsi (müəllim)",
            Responses = new Dictionary<int, string>
            {
                [200] = "Silindi.",
                [403] = "Material başqa müəllimin fənnindədir.",
                [404] = "Material tapılmadı."
            }
        };

        map["GET /api/cloud/materials/{id}/file"] = new()
        {
            Id = "cloud_material_file",
            Tag = tag,
            Summary = "Materialın endirilməsi",
            Description = "Faylı qrupun tələbələri və fənnin müəllimi endirə bilir. Anbara birbaşa link (SAS) verilmir — "
                          + "sorğu hər dəfə icazə yoxlamasından keçir və fayl `attachment` kimi qaytarılır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Fayl axını.",
                [404] = "Fayl yoxdur və ya sizə açıq deyil."
            }
        };

        map["POST /api/cloud/courses/{id}/assignments"] = new()
        {
            Id = "cloud_assignment_create",
            Tag = tag,
            Summary = "Sərbəst iş tapşırığının yaradılması (müəllim)",
            Description = "Son tarix gələcəkdə olmalıdır və UTC kimi saxlanılır. Son tarixdən sonra iş qəbul olunmur.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yaradılmış tapşırıq.",
                [400] = "Başlıq qısadır və ya son tarix keçmişdədir.",
                [403] = "Fənn başqa müəllimindir."
            }
        };

        map["DELETE /api/cloud/assignments/{id}"] = new()
        {
            Id = "cloud_assignment_delete",
            Tag = tag,
            Summary = "Tapşırığın silinməsi (müəllim)",
            Description = "Tapşırıqla birlikdə ona göndərilmiş bütün işlər və fayllar silinir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Silindi.",
                [403] = "Tapşırıq başqa müəllimindir.",
                [404] = "Tapşırıq tapılmadı."
            }
        };

        map["GET /api/cloud/assignments/{id}/submissions"] = new()
        {
            Id = "cloud_submissions",
            Tag = tag,
            Summary = "Tapşırığa gələn işlər (müəllim)",
            Description = "Yoxlanmamışlar əvvəldə gəlir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Göndərilmiş işlər.",
                [403] = "Tapşırıq başqa müəllimindir.",
                [404] = "Tapşırıq tapılmadı."
            }
        };

        map["POST /api/cloud/assignments/{id}/submissions"] = new()
        {
            Id = "cloud_submission_create",
            Tag = tag,
            Summary = "Sərbəst işin göndərilməsi (tələbə)",
            Description = "`multipart/form-data`: `file` və könüllü `note`. PDF, DOCX və ya PPTX (ən çox 25 MB). "
                          + "Hər tapşırığa bir iş olur: son tarixə qədər yeni fayl köhnəsini əvəz edir, "
                          + "müəllim işi yoxladıqdan sonra isə əvəzlənmir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Göndərilmiş iş.",
                [400] = "Son tarix keçib, iş artıq yoxlanılıb və ya fayl qaydalara uyğun deyil.",
                [404] = "Tapşırıq yoxdur və ya sizin qrupunuza aid deyil."
            }
        };

        map["DELETE /api/cloud/submissions/{id}"] = new()
        {
            Id = "cloud_submission_withdraw",
            Tag = tag,
            Summary = "İşin geri götürülməsi (tələbə)",
            Description = "Yalnız son tarixə qədər və müəllim yoxlamayıbsa.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Geri götürüldü.",
                [400] = "Son tarix keçib və ya iş artıq yoxlanılıb.",
                [403] = "İş başqa tələbənindir.",
                [404] = "İş tapılmadı."
            }
        };

        map["POST /api/cloud/submissions/{id}/review"] = new()
        {
            Id = "cloud_submission_review",
            Tag = tag,
            Summary = "İşin qiymətləndirilməsi (müəllim)",
            Description = "Bal 0–10 aralığındadır (sərbəst iş 10 ballıqdır) və boş qoyula bilər — o halda yalnız rəy yazılır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yoxlanılmış iş.",
                [400] = "Bal aralıqdan kənardır.",
                [403] = "İş başqa müəllimin fənnindədir.",
                [404] = "İş tapılmadı."
            }
        };

        map["GET /api/cloud/submissions/{id}/file"] = new()
        {
            Id = "cloud_submission_file",
            Tag = tag,
            Summary = "Göndərilmiş işin endirilməsi",
            Description = "Yalnız işin sahibi və fənnin müəllimi endirə bilir — qrup yoldaşları da görmür.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Fayl axını.",
                [404] = "Fayl yoxdur və ya sizə açıq deyil."
            }
        };
    }
}
