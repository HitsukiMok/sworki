using Microsoft.AspNetCore.Html;

namespace SWorki.Web.Services
{
    /// <summary>Inline 24px stroke icons (currentColor) for the job pages (FE-S3-01).</summary>
    public static class Icons
    {
        private static readonly Dictionary<string, string> Paths = new()
        {
            ["plus"] = "<path d='M12 5v14M5 12h14'/>",
        };

        /// <summary>Phone-only icon (class "mi"); responsive.css shows it only on phone widths.</summary>
        public static IHtmlContent Mi(string name) =>
            new HtmlString($"<svg class=\"mi\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\">{Paths.GetValueOrDefault(name, "")}</svg>");
    }
}
