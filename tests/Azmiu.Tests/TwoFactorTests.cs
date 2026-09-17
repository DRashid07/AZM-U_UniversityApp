using System.Net;
using System.Net.Http.Json;
using Azmiu.Shared.Dtos.Auth;
using OtpNet;

namespace Azmiu.Tests;

public class TwoFactorTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public TwoFactorTests(ApiFactory factory) => _factory = factory;

    // xUnit hər test üçün yeni instansiya yaradır — addım testin öz addımıdır.
    private long _step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;

    /// <summary>
    /// Identity ±2 addımlıq (30 s) pəncərəni qəbul edir, API isə istifadə olunmuş kodu təkrar qəbul etmir —
    /// ona görə hər əməliyyat ayrı addımın kodunu işlədir. Kod addımın ortasına görə hesablanır.
    /// </summary>
    private string Code(string sharedKey, int offset = 0)
    {
        var totp = new Totp(Base32Encoding.ToBytes(sharedKey.Replace(" ", string.Empty).ToUpperInvariant()));
        return totp.ComputeTotp(DateTimeOffset.FromUnixTimeSeconds((_step + offset) * 30 + 15).UtcDateTime);
    }

    /// <summary>
    /// Test addım sərhədinə yaxın başlasa, server vaxtı növbəti addıma keçər və ±2 kənarındakı kod rədd olunar
    /// (Identity saniyəni yuvarlaqlaşdırır). Ona görə addımın son 10 saniyəsində növbəti addım gözlənilir.
    /// </summary>
    private async Task StartInFreshStepAsync()
    {
        var intoStep = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 30_000;
        if (intoStep > 20_000)
            await Task.Delay(TimeSpan.FromMilliseconds(30_000 - intoStep + 500));
        _step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
    }

    private async Task<(string Email, string SharedKey, List<string> RecoveryCodes)> CreateUserWithTwoFactorAsync()
    {
        await StartInFreshStepAsync();
        var email = await _factory.CreateStudentAsync();
        var auth = await _factory.LoginAsync(_factory.CreateClient(), email);
        using var client = _factory.CreateClient(auth.AccessToken);

        var setup = await client.GetFromJsonAsync<TwoFactorSetupResponse>("/api/auth/2fa/setup");
        Assert.NotNull(setup);
        Assert.StartsWith("otpauth://totp/", setup!.AuthenticatorUri);

        using var enable = await client.PostAsJsonAsync("/api/auth/2fa/enable", new TwoFactorCodeRequest { Code = Code(setup.SharedKey, -2) });
        Assert.Equal(HttpStatusCode.OK, enable.StatusCode);
        var codes = await enable.Content.ReadFromJsonAsync<RecoveryCodesResponse>();
        Assert.Equal(10, codes!.Codes.Count);

        return (email, setup.SharedKey, codes.Codes);
    }

    private async Task<AuthResponse> StartLoginAsync(string email)
    {
        using var response = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = email, Password = ApiFactory.DefaultPassword });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private async Task<HttpResponseMessage> CompleteLoginAsync(string twoFactorToken, string code) =>
        await _factory.CreateClient().PostAsJsonAsync("/api/auth/login-2fa",
            new LoginTwoFactorRequest { TwoFactorToken = twoFactorToken, Code = code });

    [Fact]
    public async Task Login_WithTwoFactor_ReturnsOnlyPendingToken()
    {
        var (email, _, _) = await CreateUserWithTwoFactorAsync();

        var pending = await StartLoginAsync(email);

        Assert.True(pending.RequiresTwoFactor);
        Assert.False(string.IsNullOrEmpty(pending.TwoFactorToken));
        Assert.Empty(pending.AccessToken);
        Assert.Empty(pending.RefreshToken);
    }

    /// <summary>
    /// V7-dəki boşluğun reqressiya testi: ara token yalnız şifrə ilə alınır və API-də giriş tokeni kimi
    /// qəbul olunmamalıdır — əks halda kod soruşulmadan 2FA söndürülə bilərdi.
    /// </summary>
    [Fact]
    public async Task PendingTwoFactorToken_IsNotAcceptedAsBearerToken()
    {
        var (email, _, _) = await CreateUserWithTwoFactorAsync();
        var pending = await StartLoginAsync(email);
        using var attacker = _factory.CreateClient(pending.TwoFactorToken);

        using var me = await attacker.GetAsync("/api/auth/me");
        using var status = await attacker.GetAsync("/api/auth/2fa/status");
        using var disable = await attacker.PostAsJsonAsync("/api/auth/2fa/disable", new TwoFactorCodeRequest { Code = "000000" });

        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, status.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, disable.StatusCode);
    }

    [Fact]
    public async Task AccessToken_IsNotAcceptedAsPendingTwoFactorToken()
    {
        var (email, sharedKey, _) = await CreateUserWithTwoFactorAsync();
        using var login = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, Code(sharedKey, -1));
        var tokens = await login.Content.ReadFromJsonAsync<AuthResponse>();

        using var response = await CompleteLoginAsync(tokens!.AccessToken, Code(sharedKey, 1));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task LoginTwoFactor_WithValidCode_ReturnsTokens_AndCodeCannotBeReplayed()
    {
        var (email, sharedKey, _) = await CreateUserWithTwoFactorAsync();
        var code = Code(sharedKey, 0);

        using var first = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, code);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var auth = await first.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.False(string.IsNullOrEmpty(auth!.AccessToken));
        Assert.False(auth.RequiresTwoFactor);

        using var replay = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, code);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [Fact]
    public async Task RecoveryCode_WorksOnlyOnce_InAnyCaseAndWithoutDash()
    {
        var (email, _, recoveryCodes) = await CreateUserWithTwoFactorAsync();
        var typed = recoveryCodes[0].Replace("-", string.Empty).ToLowerInvariant();

        using var first = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, typed);
        using var second = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, recoveryCodes[0]);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
    }

    [Fact]
    public async Task WrongCodes_LockTheAccount()
    {
        var (email, _, _) = await CreateUserWithTwoFactorAsync();

        for (var i = 0; i < 5; i++)
        {
            using var wrong = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, "000000");
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        // Kilid açılana qədər şifrə ilə giriş də bağlıdır.
        using var locked = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = email, Password = ApiFactory.DefaultPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Contains("15 dəqiqə", await ApiError.ReadAsync(locked));
    }

    [Fact]
    public async Task GuessingDisableCode_WithStolenSession_LocksTheAccount()
    {
        var (email, sharedKey, _) = await CreateUserWithTwoFactorAsync();
        using var login = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, Code(sharedKey, -1));
        var tokens = await login.Content.ReadFromJsonAsync<AuthResponse>();
        using var client = _factory.CreateClient(tokens!.AccessToken);

        for (var i = 0; i < 5; i++)
        {
            using var wrong = await client.PostAsJsonAsync("/api/auth/2fa/disable", new TwoFactorCodeRequest { Code = $"00000{i}" });
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        }

        // Kilid altında düzgün kod da qəbul olunmur, 2FA aktiv qalır.
        using var locked = await client.PostAsJsonAsync("/api/auth/2fa/disable", new TwoFactorCodeRequest { Code = Code(sharedKey, 1) });
        Assert.Contains("15 dəqiqə", await ApiError.ReadAsync(locked));
        var status = await client.GetFromJsonAsync<TwoFactorStatusResponse>("/api/auth/2fa/status");
        Assert.True(status!.Enabled);
    }

    [Fact]
    public async Task TamperedPendingToken_IsRejected()
    {
        var (email, sharedKey, _) = await CreateUserWithTwoFactorAsync();
        var token = (await StartLoginAsync(email)).TwoFactorToken;
        var tampered = token[..^4] + (token[^4] == 'A' ? "BBBB" : "AAAA");

        using var response = await CompleteLoginAsync(tampered, Code(sharedKey, 1));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Setup_WhenAlreadyEnabled_DoesNotRevealKey()
    {
        var (email, sharedKey, _) = await CreateUserWithTwoFactorAsync();
        var auth = (await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, Code(sharedKey, 2)));
        var tokens = await auth.Content.ReadFromJsonAsync<AuthResponse>();
        using var client = _factory.CreateClient(tokens!.AccessToken);

        using var setup = await client.GetAsync("/api/auth/2fa/setup");

        Assert.Equal(HttpStatusCode.Conflict, setup.StatusCode);
        Assert.DoesNotContain(sharedKey.Replace(" ", string.Empty), (await setup.Content.ReadAsStringAsync()).Replace(" ", string.Empty));
    }

    [Fact]
    public async Task Enable_WithWrongCode_Fails_AndStatusStaysOff()
    {
        var email = await _factory.CreateStudentAsync();
        var auth = await _factory.LoginAsync(_factory.CreateClient(), email);
        using var client = _factory.CreateClient(auth.AccessToken);
        await client.GetFromJsonAsync<TwoFactorSetupResponse>("/api/auth/2fa/setup");

        using var enable = await client.PostAsJsonAsync("/api/auth/2fa/enable", new TwoFactorCodeRequest { Code = "123456" });
        var status = await client.GetFromJsonAsync<TwoFactorStatusResponse>("/api/auth/2fa/status");

        Assert.Equal(HttpStatusCode.BadRequest, enable.StatusCode);
        Assert.False(status!.Enabled);
    }

    [Fact]
    public async Task Disable_RequiresCode_ThenLoginNeedsOnlyPassword_AndEmailsAreSent()
    {
        var (email, sharedKey, _) = await CreateUserWithTwoFactorAsync();
        Assert.NotNull(await _factory.Emails.WaitForAsync(email, "aktivdir"));

        using var login = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, Code(sharedKey, -1));
        var tokens = await login.Content.ReadFromJsonAsync<AuthResponse>();
        using var client = _factory.CreateClient(tokens!.AccessToken);

        using var withoutCode = await client.PostAsJsonAsync("/api/auth/2fa/disable", new TwoFactorCodeRequest { Code = "111111" });
        Assert.Equal(HttpStatusCode.BadRequest, withoutCode.StatusCode);

        using var disable = await client.PostAsJsonAsync("/api/auth/2fa/disable", new TwoFactorCodeRequest { Code = Code(sharedKey, 1) });
        Assert.Equal(HttpStatusCode.NoContent, disable.StatusCode);

        var afterDisable = await StartLoginAsync(email);
        Assert.False(afterDisable.RequiresTwoFactor);
        Assert.False(string.IsNullOrEmpty(afterDisable.AccessToken));
        Assert.NotNull(await _factory.Emails.WaitForAsync(email, "söndürüldü"));
    }

    [Fact]
    public async Task PendingToken_BecomesInvalid_WhenTwoFactorIsDisabled()
    {
        var (email, sharedKey, _) = await CreateUserWithTwoFactorAsync();
        var stalePending = (await StartLoginAsync(email)).TwoFactorToken;

        using var login = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, Code(sharedKey, -1));
        var tokens = await login.Content.ReadFromJsonAsync<AuthResponse>();
        using var client = _factory.CreateClient(tokens!.AccessToken);
        using var disable = await client.PostAsJsonAsync("/api/auth/2fa/disable", new TwoFactorCodeRequest { Code = Code(sharedKey, 0) });
        disable.EnsureSuccessStatusCode();

        using var response = await CompleteLoginAsync(stalePending, Code(sharedKey, 1));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RegenerateRecoveryCodes_InvalidatesOldCodes()
    {
        var (email, sharedKey, oldCodes) = await CreateUserWithTwoFactorAsync();
        using var login = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, Code(sharedKey, -1));
        var tokens = await login.Content.ReadFromJsonAsync<AuthResponse>();
        using var client = _factory.CreateClient(tokens!.AccessToken);

        // Köhnə ehtiyat kodla yeni kodlar almaq olmaz.
        using var withRecovery = await client.PostAsJsonAsync("/api/auth/2fa/recovery-codes", new TwoFactorCodeRequest { Code = oldCodes[1] });
        Assert.Equal(HttpStatusCode.BadRequest, withRecovery.StatusCode);

        using var regenerate = await client.PostAsJsonAsync("/api/auth/2fa/recovery-codes", new TwoFactorCodeRequest { Code = Code(sharedKey, 0) });
        var fresh = await regenerate.Content.ReadFromJsonAsync<RecoveryCodesResponse>();
        Assert.Equal(10, fresh!.Codes.Count);

        using var oldCode = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, oldCodes[2]);
        using var newCode = await CompleteLoginAsync((await StartLoginAsync(email)).TwoFactorToken, fresh.Codes[0]);
        Assert.Equal(HttpStatusCode.Unauthorized, oldCode.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newCode.StatusCode);

        var status = await client.GetFromJsonAsync<TwoFactorStatusResponse>("/api/auth/2fa/status");
        Assert.Equal(9, status!.RecoveryCodesLeft);
    }
}
