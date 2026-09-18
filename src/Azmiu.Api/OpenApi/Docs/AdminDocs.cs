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

        AddUserAdmin(map);
    }

    private static void AddUserAdmin(Dictionary<string, OperationDoc> map)
    {
        const string tag = ApiTagCatalog.Administration;

        map["GET /api/admin/overview"] = new()
        {
            Id = "admin_overview",
            Tag = tag,
            Summary = "Panel nişanları (admin)",
            Description = "Təsdiq gözləyən (e-poçtu təsdiqlənmiş) hesabların, gözləyən qrup sorğularının və açıq şikayətlərin sayı.",
            Responses = new Dictionary<int, string> { [200] = "Saylar." }
        };

        map["GET /api/admin/users"] = new()
        {
            Id = "admin_users",
            Tag = tag,
            Summary = "İstifadəçilər (admin)",
            Description = "Ad/e-poçt üzrə axtarış (`search`), rol (`role=Student|Teacher|Admin`), qrup (`groupId`) və vəziyyət "
                          + "(`filter=Pending|Blocked`) filtrləri. Təsdiq gözləyənlər əvvəldə. Səhifə ölçüsü ən çox 100.",
            Responses = new Dictionary<int, string> { [200] = "Səhifələnmiş istifadəçi siyahısı." }
        };

        map["POST /api/admin/users/approve"] = new()
        {
            Id = "admin_users_approve",
            Tag = tag,
            Summary = "Hesabların təsdiqi (admin)",
            Description = "Universitet domenindən kənar e-poçtla qeydiyyatdan keçmiş hesablar təsdiqdən sonra buluda və elan yazmağa çıxış alır. "
                          + "Bir sorğu ilə bir neçə hesab (məs. bütün qrup) təsdiqlənir; hər birinə məktub gedir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Təsdiqlənən hesabların sayı.",
                [400] = "Seçilənlər arasında təsdiq gözləyən yoxdur."
            }
        };

        map["POST /api/admin/users/{id}/reject"] = new()
        {
            Id = "admin_user_reject",
            Tag = tag,
            Summary = "Qeydiyyatın rəddi (admin)",
            Description = "Yalnız təsdiq gözləyən hesab üçün: hesab silinir, sahibinə səbəbi (`note`) ilə məktub gedir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Rədd edildi.",
                [400] = "Hesab təsdiq gözləmir.",
                [404] = "Hesab tapılmadı."
            }
        };

        map["POST /api/admin/users/{id}/block"] = new()
        {
            Id = "admin_user_block",
            Tag = tag,
            Summary = "Hesabın bloklanması (admin)",
            Description = "Bütün sessiyalar dərhal ləğv olunur, access token də ən çox 1 dəqiqə sonra keçmir. Blok şifrə sıfırlaması ilə açılmır. "
                          + "Öz hesabını və admin hesabını bloklamaq olmur.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Bloklandı.",
                [400] = "Öz hesabı, admin hesabı və ya artıq bloklanıb.",
                [404] = "Hesab tapılmadı."
            }
        };

        map["POST /api/admin/users/{id}/unblock"] = new()
        {
            Id = "admin_user_unblock",
            Tag = tag,
            Summary = "Blokun götürülməsi (admin)",
            Responses = new Dictionary<int, string>
            {
                [200] = "Blok götürüldü.",
                [400] = "Hesab bloklanmayıb.",
                [404] = "Hesab tapılmadı."
            }
        };

        map["PUT /api/admin/users/{id}/group"] = new()
        {
            Id = "admin_user_group",
            Tag = tag,
            Summary = "Tələbənin qrupunun dəyişdirilməsi (admin)",
            Description = "`groupId: null` tələbəni qrupdan çıxarır (o, qrupunu yenidən seçir). Tələbənin gözləyən qrup sorğusu bağlanır.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Qrup dəyişdi.",
                [400] = "Hesab tələbə deyil və ya qrup tapılmadı.",
                [404] = "Hesab tapılmadı."
            }
        };

        map["POST /api/admin/users/{id}/admin"] = new()
        {
            Id = "admin_user_grant",
            Tag = tag,
            Summary = "Admin hüququnun verilməsi (admin)",
            Description = "Yalnız təsdiqlənmiş, bloklanmamış hesaba. Rol əlavə olunur (tələbə/müəllim rolu qalır); istifadəçinin sessiyaları "
                          + "bağlanır ki, yeni rol növbəti girişdə dərhal işləsin.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Admin hüququ verildi.",
                [400] = "Artıq admindir və ya hesab uyğun deyil.",
                [404] = "Hesab tapılmadı."
            }
        };

        map["DELETE /api/admin/users/{id}/admin"] = new()
        {
            Id = "admin_user_revoke",
            Tag = tag,
            Summary = "Admin hüququnun götürülməsi (admin)",
            Description = "Öz hüququnu götürmək və son admini itirmək olmur.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Admin hüququ götürüldü.",
                [400] = "Öz hesabı, son admin və ya hesab admin deyil.",
                [404] = "Hesab tapılmadı."
            }
        };

        map["GET /api/admin/group-requests"] = new()
        {
            Id = "admin_group_requests",
            Tag = tag,
            Summary = "Qrup dəyişmə sorğuları (admin)",
            Description = "`status=Pending` gözləyənləri verir; ən çox 200 son sorğu.",
            Responses = new Dictionary<int, string> { [200] = "Sorğular." }
        };

        map["POST /api/admin/group-requests/{id}/approve"] = new()
        {
            Id = "admin_group_request_approve",
            Tag = tag,
            Summary = "Qrup sorğusunun təsdiqi (admin)",
            Description = "Tələbə yeni qrupa keçir, ona bildiriş və məktub gedir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Təsdiqləndi.",
                [400] = "Sorğuya artıq baxılıb.",
                [404] = "Sorğu tapılmadı."
            }
        };

        map["POST /api/admin/group-requests/{id}/reject"] = new()
        {
            Id = "admin_group_request_reject",
            Tag = tag,
            Summary = "Qrup sorğusunun rəddi (admin)",
            Description = "`note` tələbəyə səbəb kimi göstərilir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Rədd edildi.",
                [400] = "Sorğuya artıq baxılıb.",
                [404] = "Sorğu tapılmadı."
            }
        };

        map["GET /api/admin/reports"] = new()
        {
            Id = "admin_reports",
            Tag = tag,
            Summary = "Elan şikayətləri (admin)",
            Description = "`status=Open` açıq şikayətləri verir. Hər şikayətdə eyni elana açıq şikayətlərin sayı var — qərar hamısına aiddir. "
                          + "Elan silinibsə `announcementId` boşdur, başlıq qalır.",
            Responses = new Dictionary<int, string> { [200] = "Şikayətlər." }
        };

        map["POST /api/admin/reports/{id}/resolve"] = new()
        {
            Id = "admin_report_resolve",
            Tag = tag,
            Summary = "Şikayətin qəbulu (admin)",
            Description = "Elanın bütün açıq şikayətləri qəbul edilmiş sayılır; `deleteAnnouncement=true` elanı da silir. Şikayətçilərə bildiriş gedir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Qəbul edildi.",
                [400] = "Şikayətə artıq baxılıb.",
                [404] = "Şikayət tapılmadı."
            }
        };

        map["POST /api/admin/reports/{id}/dismiss"] = new()
        {
            Id = "admin_report_dismiss",
            Tag = tag,
            Summary = "Şikayətin rəddi (admin)",
            Description = "Elan qalır; elanın bütün açıq şikayətləri rədd edilir, şikayətçilərə bildiriş gedir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "Rədd edildi.",
                [400] = "Şikayətə artıq baxılıb.",
                [404] = "Şikayət tapılmadı."
            }
        };
    }
}
