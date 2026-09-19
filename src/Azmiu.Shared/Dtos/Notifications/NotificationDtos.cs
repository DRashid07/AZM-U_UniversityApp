namespace Azmiu.Shared.Dtos.Notifications;

public class NotificationDto
{
    public int Id { get; set; }

    /// <summary><see cref="NotificationTypes"/> — ikon və rəng buna görə seçilir.</summary>
    public string Type { get; set; } = NotificationTypes.Info;

    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;

    /// <summary>Portal daxilində yol (məs. <c>/cloud</c>); boş ola bilər.</summary>
    public string? Link { get; set; }

    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class NotificationListDto
{
    public List<NotificationDto> Items { get; set; } = new();
    public int UnreadCount { get; set; }
    public bool HasMore { get; set; }
}

public static class NotificationTypes
{
    public const string Info = "info";
    public const string Assignment = "assignment";
    public const string Material = "material";
    public const string Deadline = "deadline";
    public const string Grade = "grade";
    public const string Submission = "submission";
    public const string Announcement = "announcement";
    public const string Account = "account";
    public const string GroupRequest = "group-request";
    public const string Report = "report";
    public const string Contact = "contact";
}
