using Microsoft.AspNetCore.Html;

namespace SWorki.Web.Services
{
    /// <summary>Inline 24px stroke icons (currentColor) for the app pages.</summary>
    public static class Icons
    {
        private static readonly Dictionary<string, string> Paths = new()
        {
            ["dashboard"] = "<rect x='3' y='3' width='7' height='9' rx='1.5'/><rect x='14' y='3' width='7' height='5' rx='1.5'/><rect x='14' y='12' width='7' height='9' rx='1.5'/><rect x='3' y='16' width='7' height='5' rx='1.5'/>",
            ["calendar"] = "<rect x='3' y='4.5' width='18' height='16' rx='2'/><path d='M3 9.5h18M8 2.5v4M16 2.5v4'/>",
            ["briefcase"] = "<rect x='3' y='7' width='18' height='13' rx='2'/><path d='M8.5 7V5a2 2 0 0 1 2-2h3a2 2 0 0 1 2 2v2M3 13h18'/>",
            ["send"] = "<path d='M21 3 10.5 13.5M21 3l-6.5 18-4-7.5L3 9.5 21 3Z'/>",
            ["chat"] = "<path d='M21 12a8 8 0 0 1-11.6 7.1L4 20.5l1.4-4.9A8 8 0 1 1 21 12Z'/>",
            ["shield"] = "<path d='M12 3 4.5 6v5.5c0 4.6 3.2 8.4 7.5 9.5 4.3-1.1 7.5-4.9 7.5-9.5V6L12 3Z'/><path d='m9 12 2 2 4-4'/>",
            ["user"] = "<circle cx='12' cy='8' r='4'/><path d='M4 21a8 8 0 0 1 16 0'/>",
            ["logout"] = "<path d='M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3M10 17l5-5-5-5M15 12H3'/>",
            ["plus"] = "<path d='M12 5v14M5 12h14'/>",
            ["list"] = "<path d='M8 6h13M8 12h13M8 18h13M3.5 6h.01M3.5 12h.01M3.5 18h.01'/>",
            ["users"] = "<circle cx='9' cy='8' r='3.5'/><path d='M2.5 20a6.5 6.5 0 0 1 13 0M16 4.6a3.5 3.5 0 0 1 0 6.8M18 14.3a6.5 6.5 0 0 1 3.5 5.7'/>",
            ["search"] = "<circle cx='11' cy='11' r='7'/><path d='m20 20-3.5-3.5'/>",
            ["clock"] = "<circle cx='12' cy='12' r='9'/><path d='M12 7v5l3 2'/>",
            ["pin"] = "<path d='M12 21s-7-6.2-7-11.5a7 7 0 0 1 14 0C19 14.8 12 21 12 21Z'/><circle cx='12' cy='9.5' r='2.5'/>",
            ["wifi"] = "<path d='M2 8.8a15 15 0 0 1 20 0M5 12.4a10 10 0 0 1 14 0M8.5 16a5 5 0 0 1 7 0M12 19.5h.01'/>",
            ["check"] = "<path d='m5 12.5 4.5 4.5L19 7.5'/>",
            ["check-circle"] = "<circle cx='12' cy='12' r='9'/><path d='m8 12.5 3 3 5-6'/>",
            ["circle"] = "<circle cx='12' cy='12' r='9'/>",
            ["x"] = "<path d='M6 6l12 12M18 6 6 18'/>",
            ["alert"] = "<circle cx='12' cy='12' r='9'/><path d='M12 7.5v5.5M12 16.5h.01'/>",
            ["info"] = "<circle cx='12' cy='12' r='9'/><path d='M12 11v5.5M12 7.5h.01'/>",
            ["upload"] = "<path d='M12 15V3.5M7 8.5l5-5 5 5M4 15v3.5A2.5 2.5 0 0 0 6.5 21h11a2.5 2.5 0 0 0 2.5-2.5V15'/>",
            ["file"] = "<path d='M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8l-5-5Z'/><path d='M14 3v5h5'/>",
            ["trash"] = "<path d='M4 7h16M10 11v6M14 11v6M5.5 7l1 12a2 2 0 0 0 2 2h7a2 2 0 0 0 2-2l1-12M9 7V4.5h6V7'/>",
            ["edit"] = "<path d='M4 20h4L19 9a2.8 2.8 0 0 0-4-4L4 16v4Z'/>",
            ["arrow-left"] = "<path d='M19 12H5M11 18l-6-6 6-6'/>",
            ["arrow-right"] = "<path d='M5 12h14M13 6l6 6-6 6'/>",
            ["peso"] = "<path d='M7 20V4h6a4.5 4.5 0 0 1 0 9H7M4.5 8h15M4.5 11h15'/>",
            ["star"] = "<path d='m12 3 2.7 5.6 6.1.9-4.4 4.3 1 6.1L12 17l-5.4 2.9 1-6.1-4.4-4.3 6.1-.9L12 3Z'/>",
            ["sparkle"] = "<path d='M12 3v4M12 17v4M3 12h4M17 12h4M6 6l2.5 2.5M15.5 15.5 18 18M18 6l-2.5 2.5M8.5 15.5 6 18'/>",
            ["hourglass"] = "<path d='M6 3h12M6 21h12M7 3c0 5 10 5 10 9s-10 4-10 9M17 3c0 5-10 5-10 9s10 4 10 9'/>",
        };

        // Icons are turned off site-wide (LinkedIn-style text UI); the paths stay for easy re-enabling.
        public static bool Enabled = false;

        public static IHtmlContent Svg(string name, string? cls = null) => !Enabled ? HtmlString.Empty : Draw(name, cls);

        /// <summary>Phone-only icon (class "mi"): always drawn; mobile.css hides it on wider screens.</summary>
        public static IHtmlContent Mi(string name) => Draw(name, "mi");

        static IHtmlContent Draw(string name, string? cls) =>
            new HtmlString($"<svg{(cls == null ? "" : $" class=\"{cls}\"")} viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\">{Paths.GetValueOrDefault(name, "")}</svg>");
    }
}
