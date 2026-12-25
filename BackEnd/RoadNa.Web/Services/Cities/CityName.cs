namespace RoadNa.Web.Services.Cities;

/// <summary>A city's name in a sentence.</summary>
public static class CityName
{
    /// <summary>"Greater Irbid Municipality" is "Greater Irbid", and "Aqaba (ASEZA)" is "Aqaba".</summary>
    public static string Greater(string name) => name.Split('(')[0].Replace(" Municipality", "").Trim();

    /// <summary>"Greater Irbid Municipality" is "Irbid".</summary>
    public static string Short(string name) => Greater(name).Replace("Greater ", "");
}
