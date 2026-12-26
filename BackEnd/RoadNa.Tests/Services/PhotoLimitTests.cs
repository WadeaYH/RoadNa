using System.Reflection;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Resident.Controllers;
using RoadNa.Web.Areas.Team.Controllers;
using RoadNa.Web.Infrastructure.Options;

namespace RoadNa.Tests.Services;

// The web server stops a request at 30 million bytes, whatever the form allows. The forms with several photos must raise both limits.
public class PhotoLimitTests
{
    [Theory]
    [InlineData(typeof(CreateReportController), nameof(CreateReportController.Submit), 5)]
    [InlineData(typeof(TaskController), nameof(TaskController.Photo), 4)]
    public void All_the_photos_a_form_takes_fit_in_one_request(Type controller, string action, int photos)
    {
        var method = controller.GetMethod(action)!;
        var needed = photos * new UploadOptions().MaxBytes;

        var request = Assert.IsAssignableFrom<IRequestSizeLimitMetadata>(method.GetCustomAttribute<RequestSizeLimitAttribute>());
        Assert.True(request.MaxRequestBodySize > needed);
        Assert.True(method.GetCustomAttribute<RequestFormLimitsAttribute>()!.MultipartBodyLengthLimit > needed);
    }
}
