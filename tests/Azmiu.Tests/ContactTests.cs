using System.Net;
using System.Net.Http.Json;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Contact;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Tests;

/// <summary>Əlaqə forması: müraciəti hər kəs göndərir, adminlər bildiriş alır, siyahını yalnız admin görür.</summary>
public class ContactTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ContactTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminAsync()
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        return _factory.CreateClient(auth.AccessToken);
    }

    private static CreateContactMessageRequest Message(string subject, string email = "qonaq@example.az") => new()
    {
        Name = "Leyla Hüseynova",
        Email = email,
        Topic = ContactTopic.Schedule,
        Subject = subject,
        Body = "MM-26-1 qrupunda cümə günü 3-cü para iki dəfə göstərilir."
    };

    [Fact]
    public async Task AnonymousMessage_ReachesAdmins_AndIsHandled()
    {
        using var anonymous = _factory.CreateClient();
        var subject = "Cədvəldə səhv " + Guid.NewGuid().ToString("N")[..6];
        using (var sent = await anonymous.PostAsJsonAsync("/api/contact", Message(subject, "Leyla@Example.AZ")))
            Assert.Equal(HttpStatusCode.OK, sent.StatusCode);

        using var admin = await AdminAsync();
        var list = await admin.GetFromJsonAsync<PagedResult<ContactMessageDto>>("/api/contact?status=New");
        var message = Assert.Single(list!.Items, m => m.Subject == subject);
        Assert.Equal("leyla@example.az", message.Email);
        Assert.False(message.FromAccount);
        Assert.True((await admin.GetFromJsonAsync<AdminOverviewDto>("/api/admin/overview"))!.NewContactMessages >= 1);

        await _factory.WithDbAsync(async db =>
            Assert.True(await db.Notifications.AnyAsync(n => n.Type == NotificationTypes.Contact && n.Title.Contains(subject))));

        using (var handled = await admin.PostAsync($"/api/contact/{message.Id}/handled", null))
            Assert.Equal(HttpStatusCode.OK, handled.StatusCode);
        var all = await admin.GetFromJsonAsync<PagedResult<ContactMessageDto>>("/api/contact");
        Assert.Equal(ContactStatus.Handled, all!.Items.Single(m => m.Id == message.Id).Status);

        using (var deleted = await admin.DeleteAsync($"/api/contact/{message.Id}"))
            Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        using (var gone = await admin.DeleteAsync($"/api/contact/{message.Id}"))
            Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task MessageFromAccount_IsMarked_AndOnlyAdminsReadTheList()
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), await _factory.CreateStudentAsync());
        using var student = _factory.CreateClient(auth.AccessToken);
        var subject = "Hesab sualı " + Guid.NewGuid().ToString("N")[..6];

        using (var sent = await student.PostAsJsonAsync("/api/contact", Message(subject, auth.User.Email)))
            Assert.Equal(HttpStatusCode.OK, sent.StatusCode);

        using (var forbidden = await student.GetAsync("/api/contact"))
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using (var anonymous = _factory.CreateClient())
        using (var unauthorized = await anonymous.GetAsync("/api/contact"))
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        using var admin = await AdminAsync();
        var list = await admin.GetFromJsonAsync<PagedResult<ContactMessageDto>>("/api/contact?pageSize=50");
        Assert.True(list!.Items.Single(m => m.Subject == subject).FromAccount);
    }

    [Fact]
    public async Task InvalidAndFloodMessages_AreRejected()
    {
        using var anonymous = _factory.CreateClient();

        var invalid = Message("Səhv e-poçt");
        invalid.Email = "bu-e-poct-deyil";
        using (var rejected = await anonymous.PostAsJsonAsync("/api/contact", invalid))
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        var email = $"spam_{Guid.NewGuid():N}@example.az";
        for (var i = 0; i < 5; i++)
        {
            using var accepted = await anonymous.PostAsJsonAsync("/api/contact", Message($"Müraciət {i}", email));
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        }

        using var limited = await anonymous.PostAsJsonAsync("/api/contact", Message("Altıncı müraciət", email));
        Assert.Equal(HttpStatusCode.BadRequest, limited.StatusCode);
        Assert.Contains("son bir saatda", await ApiError.ReadAsync(limited));
    }
}
