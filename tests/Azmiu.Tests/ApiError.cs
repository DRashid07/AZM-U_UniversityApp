using System.Net.Http.Json;
using System.Text.Json;

namespace Azmiu.Tests;

public static class ApiError
{
    /// <summary>JSON Azərbaycan hərflərini ə kimi escape edir — mətn yalnız parse edildikdən sonra müqayisə olunur.</summary>
    public static async Task<string> ReadAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.TryGetProperty("error", out var error) ? error.GetString() ?? string.Empty : body.ToString();
    }
}
