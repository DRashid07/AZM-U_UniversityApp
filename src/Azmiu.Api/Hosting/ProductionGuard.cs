using Azmiu.Api.Email;

namespace Azmiu.Api.Hosting;

/// <summary>
/// V7 kimi: produksiya konfiqurasiyasındakı bütün boşluqlar başlanğıcda bir siyahı ilə göstərilir və API qalxmır —
/// yarımçıq ayarla işləyib tələbələrə çatmayan məktublar və ya yanlış linklər göndərmir.
/// </summary>
public static class ProductionGuard
{
    public static void Validate(IConfiguration configuration, IHostEnvironment env, HostRunMode runMode)
    {
        if (env.IsDevelopment())
            return;

        var errors = new List<string>();

        if ((configuration["Jwt:Key"] ?? string.Empty).Contains("DEV-ONLY", StringComparison.OrdinalIgnoreCase))
            errors.Add("Jwt:Key development açarıdır — produksiyada təsadüfi açar təyin edin.");

        if ((configuration.GetValue<bool?>("Seed:DemoData") ?? false) &&
            !(configuration.GetValue<bool?>("Seed:AllowDemoDataInProduction") ?? false))
            errors.Add("Seed:DemoData produksiyada söndürülməlidir — demo tələbə hesabının parolu README-də yazılıb. " +
                       "Şüurlu istisna (məs. nümayiş) üçün Seed:AllowDemoDataInProduction=true qoyun.");

        if (runMode == HostRunMode.Normal)
        {
            var email = configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>() ?? new EmailOptions();
            if (!email.UseSmtp)
                errors.Add("Email:Smtp:Host təyin olunmalıdır — əks halda təsdiq məktubları və sıfırlama kodları tələbələrə getmir.");

            var webBaseUrl = configuration["Web:BaseUrl"];
            if (!Uri.TryCreate(webBaseUrl, UriKind.Absolute, out var webUri) ||
                (webUri.Scheme != Uri.UriSchemeHttps && !IsLocalHost(webUri)))
                errors.Add("Web:BaseUrl https URL olmalıdır — məktublardakı təsdiq və sıfırlama linkləri bu ünvana aparır.");

            if (string.IsNullOrWhiteSpace(configuration["AllowedHosts"]))
                errors.Add("AllowedHosts boş ola bilməz.");
        }

        if (errors.Count > 0)
            throw new InvalidOperationException(
                "Produksiya konfiqurasiyası natamamdır:" + Environment.NewLine +
                string.Join(Environment.NewLine, errors.Select(e => " - " + e)));
    }

    private static bool IsLocalHost(Uri uri) =>
        uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);
}
