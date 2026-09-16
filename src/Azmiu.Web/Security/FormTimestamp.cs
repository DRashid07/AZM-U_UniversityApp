using Microsoft.AspNetCore.DataProtection;

namespace Azmiu.Web.Security;

/// <summary>
/// Formun açıldığı anı serverdə imzalayır: bot sahəni saxtalaşdırıb "3 saniyə" yoxlamasından yan keçə bilmir.
/// </summary>
public sealed class FormTimestamp
{
    private const string Purpose = "Azmiu.FormTimestamp.v1";

    private readonly IDataProtector _protector;

    public FormTimestamp(IDataProtectionProvider provider) =>
        _protector = provider.CreateProtector(Purpose);

    public string Issue() =>
        _protector.Protect(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString());

    public TimeSpan? Elapsed(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        try
        {
            var raw = _protector.Unprotect(token);
            if (!long.TryParse(raw, out var issuedAt))
                return null;

            var elapsed = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - issuedAt;
            return elapsed < 0 ? TimeSpan.Zero : TimeSpan.FromMilliseconds(elapsed);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}
