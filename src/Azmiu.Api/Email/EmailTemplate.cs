using System.Net;

namespace Azmiu.Api.Email;

/// <summary>
/// V7-dəki şablonun AZMİU versiyası (rənglər azmiu.edu.az-ın göyüdür). Paraqraflar HTML kimi daxil edilir — istifadəçi mətni <see cref="Encode"/> ilə keçməlidir.
/// </summary>
public static class EmailTemplate
{
    private const string Brand = "AZMİU Tələbə Portalı";
    private const string AccentColor = "#1C4385";
    private const string TextColor = "#1f2937";
    private const string MutedColor = "#6b7280";
    private const string BorderColor = "#DCE3EF";

    public static string Build(
        string siteUrl,
        string heading,
        IEnumerable<string> paragraphs,
        string? buttonText = null,
        string? buttonUrl = null,
        string? footerNote = null,
        bool notification = false)
    {
        var host = Uri.TryCreate(siteUrl, UriKind.Absolute, out var uri) ? uri.Host : siteUrl;
        var safeSite = WebUtility.HtmlEncode(siteUrl);
        var safeHost = WebUtility.HtmlEncode(host);

        // Bildiriş məktubu (tapşırıq, qiymət, elan) hesab əməliyyatı deyil — altlıqda söndürmə yolu yazılır.
        var footer = notification
            ? $"""
               <p style="margin:0 0 6px;font-size:12px;line-height:1.6;color:{MutedColor};">
                 Bu bildiriş <a href="{safeSite}" style="color:{AccentColor};text-decoration:none;">{safeHost}</a>
                 portalındakı hesabınıza görə göndərilib.
               </p>
               <p style="margin:0;font-size:12px;line-height:1.6;color:{MutedColor};">
                 Bildiriş məktublarını <a href="{safeSite}/profile" style="color:{AccentColor};text-decoration:none;">profilinizdə</a>
                 söndürə bilərsiniz — portaldakı zəngdə yenə görünəcək.
               </p>
               """
            : $"""
               <p style="margin:0 0 6px;font-size:12px;line-height:1.6;color:{MutedColor};">
                 Bu məktub <a href="{safeSite}" style="color:{AccentColor};text-decoration:none;">{safeHost}</a>
                 saytındakı hesab əməliyyatı ilə əlaqədar avtomatik göndərilib.
               </p>
               <p style="margin:0;font-size:12px;line-height:1.6;color:{MutedColor};">
                 Bu əməliyyatı siz etməmisinizsə, bu məktubu nəzərə almayın — heç bir dəyişiklik baş verməyəcək.
               </p>
               """;

        var body = string.Join("\n", paragraphs.Select(p =>
            $"<p style=\"margin:0 0 14px;font-size:15px;line-height:1.6;color:{TextColor};\">{p}</p>"));

        var button = string.IsNullOrWhiteSpace(buttonUrl) || string.IsNullOrWhiteSpace(buttonText)
            ? string.Empty
            : $"""
               <table role="presentation" cellpadding="0" cellspacing="0" style="margin:24px 0;">
                 <tr><td style="border-radius:12px;background:{AccentColor};">
                   <a href="{WebUtility.HtmlEncode(buttonUrl)}"
                      style="display:inline-block;padding:13px 26px;font-size:15px;font-weight:600;
                             color:#ffffff;text-decoration:none;border-radius:12px;">
                     {WebUtility.HtmlEncode(buttonText)}
                   </a>
                 </td></tr>
               </table>
               <p style="margin:0 0 14px;font-size:13px;line-height:1.6;color:{MutedColor};">
                 Düymə işləmirsə, bu ünvanı brauzerə kopyalayın:<br>
                 <span style="word-break:break-all;color:{AccentColor};">{WebUtility.HtmlEncode(buttonUrl)}</span>
               </p>
               """;

        var note = string.IsNullOrWhiteSpace(footerNote)
            ? string.Empty
            : $"<p style=\"margin:0 0 14px;font-size:13px;line-height:1.6;color:{MutedColor};\">{footerNote}</p>";

        return $"""
            <div style="background:#f4f6f9;padding:28px 12px;font-family:'Segoe UI',Roboto,Helvetica,Arial,sans-serif;">
              <div style="max-width:560px;margin:0 auto;background:#ffffff;border:1px solid {BorderColor};
                          border-radius:18px;overflow:hidden;">

                <div style="padding:22px 28px;border-bottom:1px solid {BorderColor};">
                  <span style="font-size:19px;font-weight:700;color:{AccentColor};letter-spacing:-0.2px;">{Brand}</span>
                  <span style="font-size:13px;color:{MutedColor};margin-left:8px;">{safeHost}</span>
                </div>

                <div style="padding:28px;">
                  <h1 style="margin:0 0 18px;font-size:20px;line-height:1.35;color:{TextColor};font-weight:700;">
                    {WebUtility.HtmlEncode(heading)}
                  </h1>
                  {body}
                  {button}
                  {note}
                </div>

                <div style="padding:18px 28px;background:#f8fafc;border-top:1px solid {BorderColor};">
                  {footer}
                </div>

              </div>
            </div>
            """;
    }

    public static string Encode(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
