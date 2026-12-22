using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Auth;

/// <summary>
/// Who may manage a city's money, ads, proposals and SLA: that city's manager, and the super admin, who acts as the manager
/// of whichever city they are working in (the data they can reach is already limited to that city).
/// </summary>
public static class CityManagers
{
    /// <summary>True when this person may do manager work for that city.</summary>
    public static bool Manages(AppUser? person, int cityId) =>
        person is not null && (person.Role == Statuses.AppUserRole.Admin
                               || (person.Role == Statuses.AppUserRole.Manager && person.MunicipalityId == cityId));

    /// <summary>A supervisor's question goes to the city's own manager. Nobody else answers it, the super admin included.</summary>
    public static bool DecidesEscalations(string? role) => role == Statuses.AppUserRole.Manager;

    /// <summary>The city this person is doing manager work in, or null when they may not do manager work at all.</summary>
    public static int? CityOf(AppUser? person, int? workingCity) => person?.Role switch
    {
        Statuses.AppUserRole.Manager => person.MunicipalityId,
        Statuses.AppUserRole.Admin => workingCity,
        _ => null,
    };
}
