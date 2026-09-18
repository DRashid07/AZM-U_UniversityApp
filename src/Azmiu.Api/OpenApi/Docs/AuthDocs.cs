namespace Azmiu.Api.OpenApi;

public static partial class ApiDocCatalog
{
    private static void AddAuth(Dictionary<string, OperationDoc> map)
    {
        const string tag = ApiTagCatalog.Auth;

        map["POST /api/Auth/register"] = new()
        {
            Id = "auth_register",
            Tag = tag,
            Summary = "Tələbə qeydiyyatı",
            Description = "Sorğu yalnız məlumatları yoxlayır, şifrəni heşləyir və işi outbox-a yazır — hesab arxa planda yaradılır. "
                          + "Uğurlu cavab sessiya açmır: giriş yalnız e-poçt təsdiqindən sonra mümkündür. "
                          + "Cavab və onun müddəti yeni və artıq mövcud e-poçt üçün eynidir (hesabın mövcudluğu sızmasın).",
            Remove = [200],
            Responses = new Dictionary<int, string>
            {
                [200] = "Sorğu qəbul edildi; təsdiq məktubu göndərilir (gövdəsiz).",
                [400] = "Validasiya xətası — şifrə qaydaları və ya çatışmayan sahələr."
            }
        };

        map["POST /api/Auth/confirm-email"] = new()
        {
            Id = "auth_confirm_email",
            Tag = tag,
            Summary = "E-poçtun təsdiqi",
            Description = "Məktubdakı linkdəki `userId` və `token` cütünü qəbul edir. Token 24 saat etibarlıdır.",
            Remove = [200],
            Responses = new Dictionary<int, string>
            {
                [200] = "E-poçt təsdiqləndi (gövdəsiz).",
                [400] = "Link etibarsızdır və ya vaxtı bitib."
            }
        };

        map["POST /api/Auth/forgot-password"] = new()
        {
            Id = "auth_forgot_password",
            Tag = tag,
            Summary = "Parol bərpa kodunun göndərilməsi",
            Description = "E-poçtun qeydiyyatda olub-olmamasından asılı olmayaraq həmişə 200 qaytarır — hesabın mövcudluğu bu yolla öyrənilə bilməz.",
            Remove = [200],
            Responses = new Dictionary<int, string> { [200] = "Sorğu qəbul edildi (gövdəsiz)." }
        };

        map["POST /api/Auth/reset-password"] = new()
        {
            Id = "auth_reset_password",
            Tag = tag,
            Summary = "Parolun sıfırlanması",
            Description = "E-poçta gələn kod yeni parolla birlikdə göndərilir. Uğurlu sıfırlama e-poçtu da təsdiqlənmiş sayır, "
                          + "hesabın kilidini açır və bütün refresh tokenləri ləğv edir.",
            Remove = [200],
            Responses = new Dictionary<int, string>
            {
                [200] = "Parol dəyişdirildi (gövdəsiz).",
                [400] = "Kod yanlışdır, vaxtı bitib və ya yeni parol qaydalara uyğun deyil."
            }
        };

        map["POST /api/Auth/login"] = new()
        {
            Id = "auth_login",
            Tag = tag,
            Summary = "E-poçt və parolla giriş",
            Description = "Uğurlu girişdə `accessToken` + `refreshToken` cütü qaytarır. "
                          + "Hesabda 2FA aktivdirsə token cütü əvəzinə `requiresTwoFactor` və qısamüddətli `twoFactorToken` gəlir; "
                          + "axın `POST /api/Auth/login-2fa` ilə tamamlanır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Giriş uğurludur (və ya 2FA tələb olunur).",
                [401] = "E-poçt/parol yanlışdır, e-poçt təsdiqlənməyib və ya hesab kilidlənib."
            }
        };

        map["POST /api/Auth/login-2fa"] = new()
        {
            Id = "auth_login_two_factor",
            Tag = tag,
            Summary = "Girişin ikinci addımı",
            Description = "`login` cavabındakı `twoFactorToken` (5 dəqiqə etibarlıdır) və autentifikator kodu — "
                          + "və ya ehtiyat kod — ilə sessiya açılır. Ara token ayrıca audience daşıyır və adi endpoint-lərdə keçmir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Token cütü qaytarılır.",
                [401] = "Ara token və ya kod etibarsızdır, yaxud hesab kilidlənib."
            }
        };

        map["POST /api/Auth/refresh"] = new()
        {
            Id = "auth_refresh",
            Tag = tag,
            Summary = "Access tokenin yenilənməsi",
            Description = "Refresh token hər yenilənmədə rotasiya olunur — köhnə dəyər dərhal etibarsızlaşır. "
                          + "Təkrar istifadə aşkarlanarsa istifadəçinin bütün tokenləri ləğv edilir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yeni token cütü qaytarılır.",
                [401] = "Refresh token etibarsızdır, ləğv edilib və ya vaxtı bitib."
            }
        };

        map["POST /api/Auth/logout"] = new()
        {
            Id = "auth_logout",
            Tag = tag,
            Summary = "Çıxış",
            Description = "Verilən refresh tokeni ləğv edir. Token artıq etibarsızdırsa da 204 qaytarır.",
            Remove = [200],
            Responses = new Dictionary<int, string> { [204] = "Token ləğv edildi." }
        };

        map["GET /api/Auth/me"] = new()
        {
            Id = "auth_me",
            Tag = tag,
            Summary = "Cari istifadəçi",
            Description = "Access tokenin sahibinin adı, e-poçtu, qrupu və rolları.",
            Responses = new Dictionary<int, string> { [200] = "İstifadəçi məlumatı qaytarılır." }
        };

        map["POST /api/Auth/confirm-email-change"] = new()
        {
            Id = "auth_confirm_email_change",
            Tag = tag,
            Summary = "Yeni e-poçtun təsdiqi",
            Description = "`POST /api/profile/email` məktubundakı linkdən (24 saat etibarlı). Ünvan dəyişir, bütün sessiyalar bağlanır, köhnə ünvana "
                          + "xəbər gedir. Təsdiq gözləyən hesab universitet ünvanına keçəndə avtomatik təsdiqlənir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "E-poçt dəyişdi.",
                [400] = "Link etibarsızdır/vaxtı bitib və ya ünvan başqa hesabdadır."
            }
        };

        map["PUT /api/Auth/me/group"] = new()
        {
            Id = "auth_me_group",
            Tag = tag,
            Summary = "Qrupsuz tələbənin qrup seçməsi (tələbə)",
            Description = "Qrupu silinmiş (və ya heç təyin olunmamış) tələbə özünə qrup seçir. Qrupu olan tələbə buradan dəyişə bilməz — "
                          + "əks halda başqa qrupun buludunu görə bilərdi.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Yenilənmiş istifadəçi məlumatı qaytarılır.",
                [400] = "Qrup artıq təyin olunub və ya belə qrup yoxdur."
            }
        };
    }
}
