using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

public abstract class ApiClientBase
{
    protected HttpClient Http { get; }
    private readonly BffTokenProvider _tokens;

    protected ApiClientBase(HttpClient http, BffTokenProvider tokens)
    {
        Http = http;
        _tokens = tokens;
    }

    protected async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(method, url);

        var token = await _tokens.GetAccessTokenAsync(ct);
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (body is not null)
            request.Content = JsonContent.Create(body);

        return await Http.SendAsync(request, ct);
    }

    /// <summary>Fayl yükləməsi: hazır <see cref="HttpContent"/> (multipart) olduğu kimi API-yə ötürülür.</summary>
    protected async Task<HttpResponseMessage> SendContentAsync(HttpMethod method, string url, HttpContent content, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(method, url) { Content = content };

        var token = await _tokens.GetAccessTokenAsync(ct);
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await Http.SendAsync(request, ct);
    }

    /// <summary>
    /// Fayl endirməsi: cavab yaddaşa yığılmır, başlıqlar gələn kimi qaytarılır və məzmun axınla ötürülür.
    /// Cavabı çağıran tərəf bağlamalıdır.
    /// </summary>
    protected async Task<HttpResponseMessage> OpenStreamAsync(string url, CancellationToken ct = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);

        var token = await _tokens.GetAccessTokenAsync(ct);
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        try
        {
            return await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        finally
        {
            request.Dispose();
        }
    }

    /// <summary>Oxuma sorğuları: API əlçatmazdırsa səhifə çökmür, boş vəziyyət göstərir.</summary>
    protected async Task<T?> GetOrDefaultAsync<T>(string url, CancellationToken ct)
    {
        try
        {
            using var response = await SendAsync(HttpMethod.Get, url, ct: ct);
            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<T>(ct) : default;
        }
        catch (HttpRequestException)
        {
            return default;
        }
    }

    protected async Task<ApiResult<T>> SendForResultAsync<T>(HttpMethod method, string url, object? body, CancellationToken ct)
    {
        try
        {
            using var response = await SendAsync(method, url, body, ct);
            if (!response.IsSuccessStatusCode)
                return ApiResult<T>.Fail(await ApiErrorReader.ExtractAsync(response, ct));

            var json = await response.Content.ReadAsStringAsync(ct);
            var value = string.IsNullOrWhiteSpace(json)
                ? default
                : JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return ApiResult<T>.Ok(value!);
        }
        catch (HttpRequestException)
        {
            return ApiResult<T>.Fail("Serverə qoşulmaq alınmadı. Bir az sonra yenidən cəhd edin.");
        }
    }
}

public sealed record ApiResult<T>(bool Succeeded, T? Value, string? Error)
{
    public static ApiResult<T> Ok(T value) => new(true, value, null);
    public static ApiResult<T> Fail(string error) => new(false, default, error);
}
