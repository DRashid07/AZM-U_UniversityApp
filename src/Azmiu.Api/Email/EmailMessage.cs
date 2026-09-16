namespace Azmiu.Api.Email;

public sealed record EmailMessage(string ToEmail, string Subject, string HtmlBody, string Purpose);
