using System.Reflection;
using Azmiu.Api.Audit;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.SiteContent;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.SiteContent;

public class SiteContentService : ISiteContentService
{
    /// <summary>Mətnlər SiteSettings cədvəlindədir; semestr ayarları ilə qarışmasın deyə açarlar «Home:» ilə başlayır.</summary>
    public const string KeyPrefix = "Home:";

    private static readonly PropertyInfo[] TextProperties = typeof(SiteTextsDto).GetProperties()
        .Where(p => p.PropertyType == typeof(string) && p.CanWrite)
        .ToArray();

    private readonly AppDbContext _db;
    private readonly IAuditService _audit;

    public SiteContentService(AppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<HomeContentDto> GetHomeAsync(CancellationToken ct = default) => new()
    {
        Texts = await GetTextsAsync(ct),
        Services = (await Active(_db.ServiceCards).ToListAsync(ct)).Select(ToDto).ToList(),
        About = (await Active(_db.AboutBlocks).ToListAsync(ct)).Select(ToDto).ToList(),
        Testimonials = (await Active(_db.Testimonials).ToListAsync(ct)).Select(ToDto).ToList(),
        Faq = (await Active(_db.FaqItems).ToListAsync(ct)).Select(ToDto).ToList(),
        Stats = await GetStatsAsync(ct)
    };

    public async Task<SiteContentAdminDto> GetAdminAsync(CancellationToken ct = default) => new()
    {
        Texts = await GetTextsAsync(ct),
        Services = (await Ordered(_db.ServiceCards).ToListAsync(ct)).Select(ToDto).ToList(),
        About = (await Ordered(_db.AboutBlocks).ToListAsync(ct)).Select(ToDto).ToList(),
        Testimonials = (await Ordered(_db.Testimonials).ToListAsync(ct)).Select(ToDto).ToList(),
        Faq = (await Ordered(_db.FaqItems).ToListAsync(ct)).Select(ToDto).ToList()
    };

    public async Task SaveTextsAsync(SiteTextsDto dto, CancellationToken ct = default)
    {
        var existing = await _db.SiteSettings
            .Where(s => s.Key.StartsWith(KeyPrefix))
            .ToDictionaryAsync(s => s.Key, ct);

        var changed = new List<string>();
        foreach (var property in TextProperties)
        {
            var key = KeyPrefix + property.Name;
            var value = ((string?)property.GetValue(dto) ?? string.Empty).Trim();
            if (existing.TryGetValue(key, out var row))
            {
                if (row.Value == value)
                    continue;
                row.Value = value;
            }
            else
            {
                _db.SiteSettings.Add(new SiteSetting { Key = key, Value = value });
            }
            changed.Add(property.Name);
        }

        await _db.SaveChangesAsync(ct);
        if (changed.Count > 0)
            await _audit.LogAsync(AuditActions.SiteContentUpdated, "SiteTexts", null, "Mətnlər: " + string.Join(", ", changed), ct);
    }

    public Task<ServiceResult<ServiceCardDto>> SaveServiceAsync(ServiceCardDto dto, CancellationToken ct = default) =>
        SaveItemAsync(_db.ServiceCards, dto.Id, card =>
        {
            card.Label = dto.Label.Trim();
            card.Title = dto.Title.Trim();
            card.Text = dto.Text.Trim();
            card.Points = NormalizePoints(dto.Points);
            card.ButtonLabel = dto.ButtonLabel.Trim();
            card.LinkUrl = dto.LinkUrl.Trim();
            card.Icon = dto.Icon.Trim();
            card.Tone = dto.Tone;
            card.Visual = dto.Visual;
            card.SortOrder = dto.SortOrder;
            card.IsActive = dto.IsActive;
        }, ToDto, card => $"Xidmət kartı: «{card.Title}»", ct);

    public Task<ServiceResult<bool>> DeleteServiceAsync(int id, CancellationToken ct = default) =>
        DeleteItemAsync(_db.ServiceCards, id, card => $"Xidmət kartı: «{card.Title}»", ct);

    public Task<ServiceResult<AboutBlockDto>> SaveAboutAsync(AboutBlockDto dto, CancellationToken ct = default) =>
        SaveItemAsync(_db.AboutBlocks, dto.Id, block =>
        {
            block.Title = dto.Title.Trim();
            block.Text = dto.Text.Trim();
            block.Icon = dto.Icon.Trim();
            block.SortOrder = dto.SortOrder;
            block.IsActive = dto.IsActive;
        }, ToDto, block => $"«Haqqımızda» bloku: «{block.Title}»", ct);

    public Task<ServiceResult<bool>> DeleteAboutAsync(int id, CancellationToken ct = default) =>
        DeleteItemAsync(_db.AboutBlocks, id, block => $"«Haqqımızda» bloku: «{block.Title}»", ct);

    public Task<ServiceResult<TestimonialDto>> SaveTestimonialAsync(TestimonialDto dto, CancellationToken ct = default) =>
        SaveItemAsync(_db.Testimonials, dto.Id, item =>
        {
            item.AuthorName = dto.AuthorName.Trim();
            item.Role = string.IsNullOrWhiteSpace(dto.Role) ? null : dto.Role.Trim();
            item.Text = dto.Text.Trim();
            item.SortOrder = dto.SortOrder;
            item.IsActive = dto.IsActive;
        }, ToDto, item => $"Rəy: {item.AuthorName}", ct);

    public Task<ServiceResult<bool>> DeleteTestimonialAsync(int id, CancellationToken ct = default) =>
        DeleteItemAsync(_db.Testimonials, id, item => $"Rəy: {item.AuthorName}", ct);

    public Task<ServiceResult<FaqItemDto>> SaveFaqAsync(FaqItemDto dto, CancellationToken ct = default) =>
        SaveItemAsync(_db.FaqItems, dto.Id, item =>
        {
            item.Question = dto.Question.Trim();
            item.Answer = dto.Answer.Trim();
            item.SortOrder = dto.SortOrder;
            item.IsActive = dto.IsActive;
        }, ToDto, item => $"FAQ: «{item.Question}»", ct);

    public Task<ServiceResult<bool>> DeleteFaqAsync(int id, CancellationToken ct = default) =>
        DeleteItemAsync(_db.FaqItems, id, item => $"FAQ: «{item.Question}»", ct);

    private async Task<SiteTextsDto> GetTextsAsync(CancellationToken ct)
    {
        var texts = SiteTextsDefaults.Create();
        var stored = await _db.SiteSettings.AsNoTracking()
            .Where(s => s.Key.StartsWith(KeyPrefix))
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);

        foreach (var property in TextProperties)
        {
            // Məcburi sahə bazada boş qalıbsa (məs. əl ilə silinib) standart mətn göstərilir.
            if (stored.TryGetValue(KeyPrefix + property.Name, out var value) && value.Length > 0)
                property.SetValue(texts, value);
        }

        return texts;
    }

    /// <summary>Ana səhifədəki rəqəmlər: uydurma deyil, bazadan sayılır. Tələbə — «Student» rolunda olan hesab.</summary>
    private async Task<HomeStatsDto> GetStatsAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var students = await (
                from userRole in _db.UserRoles
                join role in _db.Roles on userRole.RoleId equals role.Id
                where role.Name == Roles.Student
                select userRole.UserId)
            .CountAsync(ct);

        return new HomeStatsDto
        {
            Faculties = await _db.Faculties.CountAsync(ct),
            Groups = await _db.Groups.CountAsync(ct),
            Students = students,
            Announcements = await _db.Announcements.CountAsync(a => a.ExpiresAt == null || a.ExpiresAt > now, ct)
        };
    }

    private async Task<ServiceResult<TDto>> SaveItemAsync<TEntity, TDto>(
        DbSet<TEntity> set, int id, Action<TEntity> apply, Func<TEntity, TDto> map, Func<TEntity, string> describe, CancellationToken ct)
        where TEntity : class, ISiteContentItem, new()
    {
        TEntity entity;
        if (id > 0)
        {
            if (await set.FirstOrDefaultAsync(e => e.Id == id, ct) is not { } found)
                return ServiceResult<TDto>.NotFound("Element tapılmadı — başqa admin silmiş ola bilər.");
            entity = found;
        }
        else
        {
            entity = new TEntity();
            set.Add(entity);
        }

        apply(entity);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(AuditActions.SiteContentUpdated, typeof(TEntity).Name, entity.Id.ToString(), describe(entity), ct);
        return ServiceResult<TDto>.Ok(map(entity));
    }

    private async Task<ServiceResult<bool>> DeleteItemAsync<TEntity>(
        DbSet<TEntity> set, int id, Func<TEntity, string> describe, CancellationToken ct)
        where TEntity : class, ISiteContentItem
    {
        if (await set.FirstOrDefaultAsync(e => e.Id == id, ct) is not { } entity)
            return ServiceResult<bool>.NotFound("Element tapılmadı.");

        set.Remove(entity);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(AuditActions.SiteContentDeleted, typeof(TEntity).Name, id.ToString(), describe(entity), ct);
        return ServiceResult<bool>.Ok(true);
    }

    private static IQueryable<TEntity> Ordered<TEntity>(DbSet<TEntity> set) where TEntity : class, ISiteContentItem =>
        set.AsNoTracking().OrderBy(e => e.SortOrder).ThenBy(e => e.Id);

    private static IQueryable<TEntity> Active<TEntity>(DbSet<TEntity> set) where TEntity : class, ISiteContentItem =>
        Ordered(set).Where(e => e.IsActive);

    /// <summary>Nişanlar sətirbəsətir: boş sətirlər atılır, ən çox <see cref="SiteContentRules.MaxPoints"/> qalır.</summary>
    private static string? NormalizePoints(string? points)
    {
        var lines = SiteContentRules.Points(points?.Replace("\r", string.Empty));
        return lines.Count == 0 ? null : string.Join('\n', lines);
    }

    private static ServiceCardDto ToDto(ServiceCard card) => new()
    {
        Id = card.Id, Label = card.Label, Title = card.Title, Text = card.Text, Points = card.Points,
        ButtonLabel = card.ButtonLabel, LinkUrl = card.LinkUrl, Icon = card.Icon, Tone = card.Tone, Visual = card.Visual,
        SortOrder = card.SortOrder, IsActive = card.IsActive
    };

    private static AboutBlockDto ToDto(AboutBlock block) => new()
    {
        Id = block.Id, Title = block.Title, Text = block.Text, Icon = block.Icon, SortOrder = block.SortOrder, IsActive = block.IsActive
    };

    private static TestimonialDto ToDto(Testimonial item) => new()
    {
        Id = item.Id, AuthorName = item.AuthorName, Role = item.Role, Text = item.Text, SortOrder = item.SortOrder, IsActive = item.IsActive
    };

    private static FaqItemDto ToDto(FaqItem item) => new()
    {
        Id = item.Id, Question = item.Question, Answer = item.Answer, SortOrder = item.SortOrder, IsActive = item.IsActive
    };
}
