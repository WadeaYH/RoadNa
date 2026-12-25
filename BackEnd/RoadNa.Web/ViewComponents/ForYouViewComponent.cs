using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.ForYou;

namespace RoadNa.Web.ViewComponents;

/// <summary>"For you" on the dashboard: the signed-in person's own three cards.</summary>
public sealed class ForYouViewComponent(IForYouService forYou) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() => await forYou.GetAsync() is { } page ? View(page) : Content("");
}
