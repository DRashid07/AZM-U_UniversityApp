namespace Azmiu.Api.Entities;

/// <summary>Ana səhifənin siyahı elementləri (xidmət, «Haqqımızda» bloku, rəy, FAQ): sıra və görünmə ortaqdır.</summary>
public interface ISiteContentItem
{
    int Id { get; set; }
    int SortOrder { get; set; }
    bool IsActive { get; set; }
}
