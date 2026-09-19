namespace Azmiu.Shared.Dtos.SiteContent;

/// <summary>
/// Ana səhifə mətnlərinin standart dəyərləri: admin dəyişməyənə qədər bunlar görünür. Web də istifadə edir —
/// API cavab verməsə hero boş qalmır.
/// </summary>
public static class SiteTextsDefaults
{
    public static SiteTextsDto Create() => new()
    {
        HeroEyebrow = "Azərbaycan Memarlıq və İnşaat Universiteti",
        HeroTitle = "Cədvəlin, həftən və elanların bir yerdə",
        HeroHighlight = "elanların",
        HeroDescription = "Bu həftənin üst və ya alt həftə olduğunu bir baxışda gör, qrupunun dərslərini izlə, "
                          + "universitetin rəsmi elanlarını oxu və öz elanını yerləşdir.",

        ServicesKicker = "Xidmətlər",
        ServicesTitle = "Dərsdən elana qədər — hamısı bir portalda",
        ServicesSubtitle = "AZMİU tələbəsinin hər gün baxdığı şeylər: həftə və cədvəl, telefonun təqvimi, elanlar, "
                           + "müəllimin materialları və bildirişlər.",

        AboutKicker = "Haqqımızda",
        AboutTitle = "Tələbələr üçün, universitetin məlumatı ilə",
        AboutHighlight = "universitetin",
        AboutText = "AZMİU Tələbə Portalı Azərbaycan Memarlıq və İnşaat Universitetinin tələbə və müəllimləri üçündür. "
                    + "Dərs cədvəlini fakültələrin tədris şöbəsi daxil edir, rəsmi elanları universitet yerləşdirir, "
                    + "tələbə elanlarını isə tələbələr özləri paylaşır.",

        TestimonialsTitle = "Tələbələr nə deyir?",
        TestimonialsSubtitle = "Portaldan hər gün istifadə edənlərin sözləri.",

        FaqTitle = "Tez-tez verilən suallar",
        FaqSubtitle = "Ən çox soruşulanların qısa cavabları. Hamısı «Kömək» bölməsindədir.",

        CtaTitle = "İtirdiyin əşya, satdığın kitab, yeni dərnək?",
        CtaText = "Tələbə elanı yerləşdir — bütün universitet görsün."
    };
}
