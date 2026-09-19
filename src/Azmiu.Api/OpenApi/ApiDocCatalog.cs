namespace Azmiu.Api.OpenApi;

/// <summary>
/// Endpoint-lərin sənəd mətnləri. Açar formatı: <c>"POST /api/Auth/login"</c> —
/// <see cref="AzmiuOperationTransformer"/> hər əməliyyat üçün burada uyğunluq axtarır.
/// </summary>
public static partial class ApiDocCatalog
{
    private static IReadOnlyDictionary<string, OperationDoc>? _all;

    public static IReadOnlyDictionary<string, OperationDoc> All => _all ??= Build();

    private static Dictionary<string, OperationDoc> Build()
    {
        var map = new Dictionary<string, OperationDoc>(StringComparer.Ordinal);
        AddAuth(map);
        AddTwoFactor(map);
        AddProfile(map);
        AddAcademic(map);
        AddSchedule(map);
        AddAnnouncements(map);
        AddContact(map);
        AddSiteContent(map);
        AddCloud(map);
        AddAdmin(map);
        return map;
    }
}
