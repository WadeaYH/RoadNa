namespace RoadNa.Web.Services.Briefings.Sections;

/// <summary>
/// Turns the database into facts about one subject. The numbers, the levels and the possible next steps are decided here with plain rules;
/// the model only explains them. A new subject = one more class and one line in <see cref="BriefingModule"/>.
/// </summary>
public interface IBriefingSource
{
    /// <summary>The subject, one of <see cref="BriefingSections"/>.</summary>
    string Key { get; }
    Task<BriefingFigures> ReadAsync(int municipalityId, DateTime now);
}
