using Microsoft.AspNetCore.Razor.TagHelpers;
namespace CovenantMedia.TagHelpers;
[HtmlTargetElement("church-icon")]
public sealed class ChurchIconTagHelper : TagHelper
{
 public string Name {get;set;} = "arrow-right";
 private static readonly Dictionary<string,string> Icons = new(StringComparer.Ordinal) {
  ["arrow-right"] = @"<path d=""M5 12h14"" />
  <path d=""m12 5 7 7-7 7"" />",
  ["arrow-up-right"] = @"<path d=""M7 7h10v10"" />
  <path d=""M7 17 17 7"" />",
  ["book-open"] = @"<path d=""M12 5v16"" />
  <path d=""M20.001 19A2 2 0 0022 17V5a2 2 0 00-1.999-2L16 3.002A5 5 0 0012 5a5 5 0 00-4-2H4a2 2 0 00-2 2v12a2 2 0 001.999 2H8a5 5 0 014 2 5 5 0 014-2z"" />",
  ["calendar-days"] = @"<path d=""M8 2v3"" />
  <path d=""M16 2v3"" />
  <rect x=""3"" y=""3"" width=""18"" height=""18"" rx=""2"" />
  <path d=""M3 9h18"" />
  <path d=""M8 13h.01"" />
  <path d=""M12 13h.01"" />
  <path d=""M16 13h.01"" />
  <path d=""M8 17h.01"" />
  <path d=""M12 17h.01"" />
  <path d=""M16 17h.01"" />",
  ["church"] = @"<path d=""M10 9h4"" />
  <path d=""M12 7v5"" />
  <path d=""M14 21v-3a2 2 0 0 0-4 0v3"" />
  <path d=""m18 9 3.52 2.147a1 1 0 0 1 .48.854V19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2v-6.999a1 1 0 0 1 .48-.854L6 9"" />
  <path d=""M6 21V7a1 1 0 0 1 .376-.782l5-3.999a1 1 0 0 1 1.249.001l5 4A1 1 0 0 1 18 7v14"" />",
  ["clock"] = @"<circle cx=""12"" cy=""12"" r=""10"" />
  <path d=""M12 6v6l4 2"" />",
  ["eye-off"] = @"<path d=""M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49"" />
  <path d=""M14.084 14.158a3 3 0 0 1-4.242-4.242"" />
  <path d=""M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143"" />
  <path d=""m2 2 20 20"" />",
  ["eye"] = @"<path d=""M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0"" />
  <circle cx=""12"" cy=""12"" r=""3"" />",
  ["headphones"] = @"<path d=""M3 14h3a2 2 0 0 1 2 2v3a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-7a9 9 0 0 1 18 0v7a2 2 0 0 1-2 2h-1a2 2 0 0 1-2-2v-3a2 2 0 0 1 2-2h3"" />",
  ["heart-handshake"] = @"<path d=""M19.414 14.414C21 12.828 22 11.5 22 9.5a5.5 5.5 0 0 0-9.591-3.676.6.6 0 0 1-.818.001A5.5 5.5 0 0 0 2 9.5c0 2.3 1.5 4 3 5.5l5.535 5.362a2 2 0 0 0 2.879.052 2.12 2.12 0 0 0-.004-3 2.124 2.124 0 1 0 3-3 2.124 2.124 0 0 0 3.004 0 2 2 0 0 0 0-2.828l-1.881-1.882a2.41 2.41 0 0 0-3.409 0l-1.71 1.71a2 2 0 0 1-2.828 0 2 2 0 0 1 0-2.828l2.823-2.762"" />",
  ["image"] = @"<rect width=""18"" height=""18"" x=""3"" y=""3"" rx=""2"" ry=""2"" />
  <circle cx=""9"" cy=""9"" r=""2"" />
  <path d=""m21 15-3.086-3.086a2 2 0 0 0-2.828 0L6 21"" />",
  ["mail"] = @"<path d=""m22 7-8.991 5.727a2 2 0 0 1-2.009 0L2 7"" />
  <rect x=""2"" y=""4"" width=""20"" height=""16"" rx=""2"" />",
  ["map-pin"] = @"<path d=""M20 10c0 4.993-5.539 10.193-7.399 11.799a1 1 0 0 1-1.202 0C9.539 20.193 4 14.993 4 10a8 8 0 0 1 16 0"" />
  <circle cx=""12"" cy=""10"" r=""3"" />",
  ["menu"] = @"<path d=""M4 5h16"" />
  <path d=""M4 12h16"" />
  <path d=""M4 19h16"" />",
  ["message-circle"] = @"<path d=""M2.992 16.342a2 2 0 0 1 .094 1.167l-1.065 3.29a1 1 0 0 0 1.236 1.168l3.413-.998a2 2 0 0 1 1.099.092 10 10 0 1 0-4.777-4.719"" />",
  ["phone"] = @"<path d=""M13.832 16.568a1 1 0 0 0 1.213-.303l.355-.465A2 2 0 0 1 17 15h3a2 2 0 0 1 2 2v3a2 2 0 0 1-2 2A18 18 0 0 1 2 4a2 2 0 0 1 2-2h3a2 2 0 0 1 2 2v3a2 2 0 0 1-.8 1.6l-.468.351a1 1 0 0 0-.292 1.233 14 14 0 0 0 6.392 6.384"" />",
  ["play"] = @"<path d=""M5 5a2 2 0 0 1 3.008-1.728l11.997 6.998a2 2 0 0 1 .003 3.458l-12 7A2 2 0 0 1 5 19z"" />",
  ["radio"] = @"<path d=""M16.247 7.761a6 6 0 0 1 0 8.478"" />
  <path d=""M19.075 4.933a10 10 0 0 1 0 14.134"" />
  <path d=""M4.925 19.067a10 10 0 0 1 0-14.134"" />
  <path d=""M7.753 16.239a6 6 0 0 1 0-8.478"" />
  <circle cx=""12"" cy=""12"" r=""2"" />",
  ["users-round"] = @"<path d=""M18 21a8 8 0 0 0-16 0"" />
  <circle cx=""10"" cy=""8"" r=""5"" />
  <path d=""M22 20c0-3.37-2-6.5-4-8a5 5 0 0 0-.45-8.3"" />",
 };
 public override void Process(TagHelperContext context, TagHelperOutput output)
 {
  output.TagName="svg"; output.TagMode=TagMode.StartTagAndEndTag;
  output.Attributes.RemoveAll("name");
  var extra=output.Attributes["class"]?.Value?.ToString();
  output.Attributes.SetAttribute("class", "icon" + (string.IsNullOrEmpty(extra)?"":" "+extra));
  output.Attributes.SetAttribute("xmlns","http://www.w3.org/2000/svg");
  output.Attributes.SetAttribute("viewBox","0 0 24 24");
  output.Attributes.SetAttribute("width","24"); output.Attributes.SetAttribute("height","24");
  output.Attributes.SetAttribute("fill","none"); output.Attributes.SetAttribute("stroke","currentColor");
  output.Attributes.SetAttribute("stroke-width","1.8");
  output.Attributes.SetAttribute("stroke-linecap","round"); output.Attributes.SetAttribute("stroke-linejoin","round");
  output.Attributes.SetAttribute("aria-hidden","true"); output.Attributes.SetAttribute("focusable","false");
  output.Content.SetHtmlContent(Icons.TryGetValue(Name,out var paths)?paths:Icons["arrow-right"]);
 }
}