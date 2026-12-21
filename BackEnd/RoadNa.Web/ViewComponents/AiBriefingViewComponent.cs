using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Briefings;

namespace RoadNa.Web.ViewComponents;

/// <summary>The AI analysis card: <c>@await Component.InvokeAsync("AiBriefing", new { section = "money" })</c>. Draws nothing for people who may not read it.</summary>
public sealed class AiBriefingViewComponent(IBriefingService briefings) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string section) =>
        await briefings.GetCardAsync(section) is { } card ? View(card) : Content("");
}
