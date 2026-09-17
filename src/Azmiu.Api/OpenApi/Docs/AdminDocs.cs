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
    }
}
