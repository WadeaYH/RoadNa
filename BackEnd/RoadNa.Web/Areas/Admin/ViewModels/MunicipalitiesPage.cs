using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The super admin's Municipalities screen: every city, with totals across the platform.</summary>
public sealed record MunicipalitiesPage(IReadOnlyList<MunicipalityCard> Cities)
{
    public int Live => Cities.Count(c => c.Live);
    public int Setup => Cities.Count - Live;
    public int Reports => Cities.Sum(c => c.ReportsThisMonth);
    public int Staff => Cities.Sum(c => c.StaffAccounts);
    public object Pins => Cities.Where(c => c.Lat is not null).Select(c => new { id = c.Id, name = c.Name, lat = c.Lat, lng = c.Lng, live = c.Live });
}
