namespace Azmiu.Api.Email;

public class EmailOptions
{
    public const string SectionName = "Email";

    public string From { get; set; } = "no-reply@azmiu.local";
    public string FromName { get; set; } = "AZMİU Tələbə Portalı";
    public SmtpOptions Smtp { get; set; } = new();

    public bool UseSmtp => !string.IsNullOrWhiteSpace(Smtp.Host);
}

public class SmtpOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? User { get; set; }
    public string? Password { get; set; }
    public bool EnableSsl { get; set; } = true;
}
