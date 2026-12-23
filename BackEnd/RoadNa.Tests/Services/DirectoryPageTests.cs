using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using RoadNa.Web.Controllers;

namespace RoadNa.Tests.Services;

/// <summary>/directory, the list of screens, exists only on a developer's computer.</summary>
public class DirectoryPageTests
{
    private sealed class Host(string name) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "RoadNa.Web";
        public string WebRootPath { get; set; } = "";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    // The action looks at nothing but the environment.
    private static IActionResult Open(string environment) => new HomeController(null!, new FakeCurrentUser(), new Host(environment)).Directory();

    [Fact]
    public void Shows_in_development() => Assert.IsType<ViewResult>(Open(Environments.Development));

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Is_not_found_anywhere_else(string environment) => Assert.IsType<NotFoundResult>(Open(environment));
}
