namespace Azmiu.Api.OpenApi;

public static partial class ApiDocCatalog
{
    private static void AddAdmin(Dictionary<string, OperationDoc> map)
    {
        map["GET /api/admin/audit"] = new()
        {
            Id = "admin_audit",
            Tag = ApiTagCatalog.Administration,
            Summary = "Audit jurnalı (admin)",
            Description = "İdarəetmə əməliyyatlarının izi — yeniləri əvvəldə. `action` parametri ilə bir əməliyyat növü süzülür "
                          + "(məsələn `FacultyDeleted`). Səhifə ölçüsü ən çox 100-dür. Qeydlər yalnız oxunur: silmə və redaktə endpoint-i yoxdur.",
            Responses = new Dictionary<int, string> { [200] = "Səhifələnmiş audit qeydləri." }
        };

        map["GET /api/admin/teachers"] = new()
        {
            Id = "admin_teachers",
            Tag = ApiTagCatalog.Administration,
            Summary = "Müəllim hesabları (admin)",
            Description = "Hər müəllimin neçə fənni olduğu və şifrə təyin edib-etmədiyi (`hasPassword`) göstərilir.",
            Responses = new Dictionary<int, string> { [200] = "Müəllimlərin siyahısı." }
        };

        map["POST /api/admin/teachers"] = new()
        {
            Id = "admin_teacher_create",
            Tag = ApiTagCatalog.Administration,
            Summary = "Müəllim hesabının yaradılması (admin)",
            Description = "Hesab şifrəsiz yaradılır — admin şifrəni bilmir. Müəllimə dəvət məktubu gedir və şifrəni "
                          + "«Şifrəni unutdum» axını ilə özü təyin edir. Qeydiyyat forması ilə müəllim rolunu almaq mümkün deyil.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yaradılmış müəllim hesabı.",
                [400] = "Ad qısadır və ya bu e-poçtla hesab artıq var."
            }
        };

        map["POST /api/admin/teachers/{id}/invite"] = new()
        {
            Id = "admin_teacher_invite",
            Tag = ApiTagCatalog.Administration,
            Summary = "Dəvət məktubunun təkrar göndərilməsi (admin)",
            Responses = new Dictionary<int, string>
            {
                [200] = "Məktub növbəyə yazıldı.",
                [404] = "Müəllim tapılmadı."
            }
        };

        map["DELETE /api/admin/teachers/{id}"] = new()
        {
            Id = "admin_teacher_delete",
            Tag = ApiTagCatalog.Administration,
            Summary = "Müəllim hesabının silinməsi (admin)",
            Description = "Fənləri olan müəllim silinmir: əvvəlcə fənlər (və onlardakı işlər) silinməlidir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Silindi.",
                [400] = "Müəllimin fənləri var.",
                [404] = "Müəllim tapılmadı."
            }
        };
    }
}
