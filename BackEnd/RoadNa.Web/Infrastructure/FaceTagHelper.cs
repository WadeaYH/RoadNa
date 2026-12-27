using System.Net;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Razor.TagHelpers;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Infrastructure;

/// <summary>
/// The one shared part for a person's photo. The square with the initials gets face="12", and the photo lies over the initials when there is one that this viewer may see.
/// The initials stay under it, also while it loads or when it fails (js/ui.js takes a broken one away). Styles: .face-photo in css/base.css.
/// face-name is only for a place where the name is not written beside the square; then it is the text of the photo.
/// </summary>
[HtmlTargetElement(Attributes = "face")]
public sealed class FaceTagHelper(IPersonPhotoService photos) : TagHelper
{
    [HtmlAttributeName("face")] public int? Person { get; set; }
    [HtmlAttributeName("face-name")] public string? Name { get; set; }
    [HtmlAttributeName("face-large")] public bool Large { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        if (Person is not int id || await photos.MarkAsync(id) is not { } mark) return;
        output.AddClass("has-face", System.Text.Encodings.Web.HtmlEncoder.Default);
        // "v" changes with the photo, so a page that is still open never shows the old one from its memory.
        output.PostContent.AppendHtml($"<img class=\"face-photo\" src=\"/account/photo/{id}?{(Large ? "size=large&amp;" : "")}v={mark}\" alt=\"{WebUtility.HtmlEncode(Name)}\" decoding=\"async\">");
    }
}
