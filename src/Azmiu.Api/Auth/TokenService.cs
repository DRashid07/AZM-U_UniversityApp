using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Azmiu.Api.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Azmiu.Api.Auth;

public sealed record TwoFactorTicket(Guid UserId, string SecurityStamp);

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateAccessToken(ApplicationUser user, IEnumerable<string> roles);
    string CreateTwoFactorToken(ApplicationUser user);
    TwoFactorTicket? ValidateTwoFactorToken(string token);
    string GenerateRefreshToken();
    string HashToken(string token);
}

public class TokenService : ITokenService
{
    public const string PurposeClaim = "purpose";
    private const string TwoFactorPurpose = "2fa";
    private const string SecurityStampClaim = "sstamp";
    private static readonly TimeSpan TwoFactorLifetime = TimeSpan.FromMinutes(5);

    private readonly JwtOptions _options;

    public TokenService(IOptions<JwtOptions> options) => _options = options.Value;

    /// <summary>
    /// 2FA ara tokeni access token-dən fərqli audience daşıyır. V7-də audience eyni idi və API bu tokeni
    /// (yalnız şifrə ilə alınır) adi giriş tokeni kimi qəbul edirdi — kod soruşulmadan qorunan endpoint-lər açılırdı.
    /// </summary>
    public string TwoFactorAudience => _options.Audience + ".2fa";

    public (string Token, DateTime ExpiresAt) CreateAccessToken(ApplicationUser user, IEnumerable<string> roles)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new("name", user.FullName)
        };

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        return (Write(claims, _options.Audience, expiresAt), expiresAt);
    }

    public string CreateTwoFactorToken(ApplicationUser user)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(PurposeClaim, TwoFactorPurpose),
            // Şifrə sıfırlananda və ya 2FA söndürüləndə gözləyən ara tokenlər də etibarsız olur.
            new Claim(SecurityStampClaim, user.SecurityStamp ?? string.Empty)
        };

        return Write(claims, TwoFactorAudience, DateTime.UtcNow.Add(TwoFactorLifetime));
    }

    public TwoFactorTicket? ValidateTwoFactorToken(string token)
    {
        try
        {
            var principal = new JwtSecurityTokenHandler().ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = _options.Issuer,
                ValidateAudience = true,
                ValidAudience = TwoFactorAudience,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = SigningKey(),
                ClockSkew = TimeSpan.FromSeconds(30)
            }, out _);

            if (principal.FindFirstValue(PurposeClaim) != TwoFactorPurpose)
                return null;

            var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
                      ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(sub, out var id)
                ? new TwoFactorTicket(id, principal.FindFirstValue(SecurityStampClaim) ?? string.Empty)
                : null;
        }
        catch (Exception)
        {
            // Token müştəridən gəlir: formatı pozuq, imzası və ya müddəti səhv — hamısı "etibarsız" deməkdir.
            return null;
        }
    }

    public string GenerateRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private SymmetricSecurityKey SigningKey() => new(Encoding.UTF8.GetBytes(_options.Key));

    private string Write(IEnumerable<Claim> claims, string audience, DateTime expiresAt)
    {
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: new SigningCredentials(SigningKey(), SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
