namespace Azmiu.Api.OpenApi;

public static partial class ApiDocCatalog
{
    private static void AddContact(Dictionary<string, OperationDoc> map)
    {
        const string tag = ApiTagCatalog.Contact;

        map["POST /api/contact"] = new()
        {
            Id = "contact_send",
            Tag = tag,
            Summary = "Müraciətin göndərilməsi (public)",
            Description = "Əlaqə formasından: ad, e-poçt, mövzu (`Portal`, `Schedule`, `Account`, `Suggestion`, `Other`), qısa başlıq və mətn. "
                          + "Daxil olmadan da göndərilir; token varsa müraciət hesaba bağlanır (admin qrupu görür). Adminlərə bildiriş gedir, "
                          + "portal cavab məktubu göndərmir. Eyni e-poçtdan saatda ən çox 5 müraciət; `contact` rate limit siyasəti tətbiq olunur "
                          + "(ziyarətçi üzrə limit Web-dədir).",
            Responses = new Dictionary<int, string>
            {
                [200] = "Müraciətin id-si.",
                [400] = "Sahələr düzgün doldurulmayıb və ya bu ünvandan çox müraciət gəlib."
            }
        };

        map["GET /api/contact"] = new()
        {
            Id = "contact_list",
            Tag = tag,
            Summary = "Müraciətlərin siyahısı (admin)",
            Description = "Baxılmamışlar əvvəldə, sonra yenidən köhnəyə. `status` (`New`, `Handled`) ilə süzülür; səhifə ölçüsü ən çox 50-dir.",
            Responses = new Dictionary<int, string> { [200] = "Səhifələnmiş müraciətlər." }
        };

        map["POST /api/contact/{id}/handled"] = new()
        {
            Id = "contact_mark_handled",
            Tag = tag,
            Summary = "Müraciət baxıldı kimi işarələnir (admin)",
            Description = "Cavab müraciətçinin e-poçtuna adminin öz poçtundan yazılır; bu əməliyyat yalnız vəziyyəti dəyişir.",
            Responses = new Dictionary<int, string>
            {
                [200] = "İşarələndi.",
                [404] = "Müraciət tapılmadı."
            }
        };

        map["DELETE /api/contact/{id}"] = new()
        {
            Id = "contact_delete",
            Tag = tag,
            Summary = "Müraciətin silinməsi (admin)",
            Responses = new Dictionary<int, string>
            {
                [200] = "Müraciət silindi.",
                [404] = "Müraciət tapılmadı."
            }
        };
    }
}
