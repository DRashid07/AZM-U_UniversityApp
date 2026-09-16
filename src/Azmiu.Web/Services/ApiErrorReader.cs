using System.Net;
using System.Text.Json;

namespace Azmiu.Web.Services;

public static class ApiErrorReader
{
    public const string DefaultError = "Əməliyyat alınmadı.";

    /// <summary>
    /// API-nin öz mesajı üstündür (məs. girişdə 401 + "E-poçt və ya şifrə yanlışdır");
    /// gövdə boşdursa status koduna görə ümumi mətn qaytarılır.
    /// </summary>
    public static async Task<string> ExtractAsync(HttpResponseMessage response, CancellationToken ct = default)
    {
        var message = await ReadBodyAsync(response, ct);
        if (message is not null)
            return message;

        return response.StatusCode switch
        {
            HttpStatusCode.TooManyRequests => "Çox sayda müraciət göndərildi. Bir neçə dəqiqədən sonra təkrar cəhd edin.",
            HttpStatusCode.Unauthorized => "Sessiyanın vaxtı bitib. Yenidən daxil olun.",
            HttpStatusCode.Forbidden => "Bu əməliyyat üçün icazəniz yoxdur.",
            HttpStatusCode.NotFound => "Tapılmadı.",
            _ => DefaultError
        };
    }

    private static async Task<string?> ReadBodyAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var json = await response.Content.ReadAsStringAsync(ct);
            if (string.IsNullOrWhiteSpace(json))
                return null;

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            var messages = new List<string>();

            if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String)
                messages.Add(error.GetString()!);

            if (root.TryGetProperty("errors", out var errors))
            {
                if (errors.ValueKind == JsonValueKind.Array)
                    messages.AddRange(errors.EnumerateArray()
                        .Where(x => x.ValueKind == JsonValueKind.String)
                        .Select(x => x.GetString()!));
                else if (errors.ValueKind == JsonValueKind.Object)
                    foreach (var property in errors.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Array))
                        messages.AddRange(property.Value.EnumerateArray()
                            .Where(x => x.ValueKind == JsonValueKind.String)
                            .Select(x => x.GetString()!));
            }

            if (messages.Count == 0 && root.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
                messages.Add(title.GetString()!);

            var distinct = messages.Where(m => !string.IsNullOrWhiteSpace(m)).Distinct().ToList();
            return distinct.Count > 0 ? string.Join(" ", distinct) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
