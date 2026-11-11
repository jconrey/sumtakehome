using System.Text;
using Pay.Core;
using Pay.Web.Site;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
// Lowercase URLs, no trailing slash: /texas-paycheck-calculator
builder.Services.Configure<RouteOptions>(o => { o.LowercaseUrls = true; o.AppendTrailingSlash = false; });
builder.Services.AddSingleton(TaxTables.Load());
// Yearly return figures for each filing year the no-tax-on-overtime calculator covers.
builder.Services.AddSingleton<IReadOnlyDictionary<int, AnnualTax>>(AnnualTax.Years.ToDictionary(y => y, AnnualTax.Load));
// The 1099 tax calculator's figures for the current year (self-employment.json on top of the tables above).
builder.Services.AddSingleton(ContractorTaxData.Load());
builder.Services.AddSingleton(TraceLabels.Load());
builder.Services.AddSingleton<ModuleImportMap>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
}

app.UseStatusCodePagesWithReExecute("/not-found");
app.UseStaticFiles();
app.UseRouting();
app.MapRazorPages();

// The site is exported to static HTML (tools/export-static.js), so these are generated at build time too.
app.MapGet("/sitemap.xml", () =>
{
    var xml = new StringBuilder();
    xml.AppendLine("""<?xml version="1.0" encoding="UTF-8"?>""");
    xml.AppendLine("""<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">""");
    foreach (var path in SiteCatalog.LivePaths())
    {
        var loc = path == "/" ? SiteCatalog.BaseUrl + "/" : SiteCatalog.BaseUrl + path;
        xml.AppendLine($"  <url><loc>{loc}</loc></url>");
    }
    xml.AppendLine("</urlset>");
    return Results.Text(xml.ToString(), "application/xml");
});

app.MapGet("/robots.txt", () => Results.Text(
    $"User-agent: *\nAllow: /\n\nSitemap: {SiteCatalog.BaseUrl}/sitemap.xml\n", "text/plain"));

app.Run();
