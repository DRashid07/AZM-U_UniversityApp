namespace Azmiu.Api.OpenApi;

public static partial class ApiDocCatalog
{
    private static void AddTwoFactor(Dictionary<string, OperationDoc> map)
    {
        const string tag = ApiTagCatalog.TwoFactor;

        map["GET /api/Auth/2fa/status"] = new()
        {
            Id = "two_factor_status",
            Tag = tag,
            Summary = "2FA vəziyyəti",
            Description = "Doğrulamanın aktiv olub-olmadığını və qalan ehtiyat kodların sayını qaytarır.",
            Responses = new Dictionary<int, string> { [200] = "Vəziyyət qaytarılır." }
        };

        map["GET /api/Auth/2fa/setup"] = new()
        {
            Id = "two_factor_setup",
            Tag = tag,
            Summary = "Autentifikator üçün açar və QR",
            Description = "Yeni gizli açar yaradır və `otpauth://` URI-si ilə birlikdə qaytarır. "
                          + "Açar yalnız `2fa/enable` düzgün kodla çağırılanda qüvvəyə minir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Açar və QR məlumatı qaytarılır.",
                [409] = "Doğrulama artıq aktivdir — əvvəlcə söndürülməlidir."
            }
        };

        map["POST /api/Auth/2fa/enable"] = new()
        {
            Id = "two_factor_enable",
            Tag = tag,
            Summary = "2FA-nın aktivləşdirilməsi",
            Description = "Autentifikatordakı 6 rəqəmli kod doğrulanır və ehtiyat kodlar qaytarılır. "
                          + "Ehtiyat kodlar yalnız bu cavabda görünür — sonra yalnız yenidən yaradıla bilər.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Doğrulama aktivləşdi; ehtiyat kodlar qaytarılır.",
                [400] = "Kod yanlışdır və ya doğrulama artıq aktivdir."
            }
        };

        map["POST /api/Auth/2fa/disable"] = new()
        {
            Id = "two_factor_disable",
            Tag = tag,
            Summary = "2FA-nın söndürülməsi",
            Description = "Oğurlanmış sessiya ilə söndürülməsin deyə autentifikator kodu (və ya ehtiyat kod) tələb olunur; "
                          + "səhv kodlar hesabın kilid sayğacına yazılır.",
            Remove = [200],
            Responses = new Dictionary<int, string>
            {
                [204] = "Doğrulama söndürüldü.",
                [400] = "Kod yanlışdır və ya çox sayda uğursuz cəhdə görə hesab kilidlənib."
            }
        };

        map["POST /api/Auth/2fa/recovery-codes"] = new()
        {
            Id = "two_factor_recovery_codes",
            Tag = tag,
            Summary = "Ehtiyat kodların yenilənməsi",
            Description = "Yalnız autentifikator kodu ilə işləyir — köhnə ehtiyat kodla yenilərini almaq olmaz. "
                          + "Yeni dəst yaradılanda köhnələri dərhal etibarsızlaşır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yeni ehtiyat kodlar qaytarılır.",
                [400] = "Kod yanlışdır, doğrulama aktiv deyil və ya hesab kilidlənib."
            }
        };
    }
}
