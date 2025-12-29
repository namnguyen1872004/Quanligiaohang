using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;
using System.Net;
using WedNightFury.Models;
using WedNightFury.Services;

var builder = WebApplication.CreateBuilder(args);

// ===================== QuestPDF =====================
QuestPDF.Settings.License = LicenseType.Community;

// ===================== MVC =====================
builder.Services.AddControllersWithViews();

// ===================== DbContext (MySQL) =====================
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

// ===================== HttpContextAccessor =====================
builder.Services.AddHttpContextAccessor();

// ===================== DI Services (App) =====================
builder.Services.AddScoped<IOrderTrackingService, OrderTrackingService>();
builder.Services.AddScoped<IGeoCodingService, NominatimGeoCodingService>();

// ✅ Bind config MoMo từ appsettings.json -> class MoMoSettings
builder.Services.Configure<MoMoSettings>(builder.Configuration.GetSection("MoMo"));

// ✅ Typed HttpClient cho MoMo (khuyên dùng)
builder.Services.AddHttpClient<IMoMoPaymentService, MoMoPaymentService>((sp, client) =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
    client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");

    // Nếu bạn muốn set BaseAddress cho đẹp log:
    var opt = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<MoMoSettings>>().Value;

    if (!string.IsNullOrWhiteSpace(opt.Endpoint) &&
        Uri.TryCreate(opt.Endpoint, UriKind.Absolute, out var endpointUri))
    {
        client.BaseAddress = new Uri(endpointUri.GetLeftPart(UriPartial.Authority) + "/");
    }
});

// ===================== Anti-forgery =====================
builder.Services.AddAntiforgery(o =>
{
    o.Cookie.Name = "NF.AntiForgery";
    o.Cookie.HttpOnly = true;
    o.Cookie.IsEssential = true;

    if (builder.Environment.IsDevelopment())
    {
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    }
    else
    {
        o.Cookie.SameSite = SameSiteMode.None;
        o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    }
});

// ===================== Cookie Policy =====================
builder.Services.Configure<CookiePolicyOptions>(options =>
{
    options.MinimumSameSitePolicy = SameSiteMode.Unspecified;
    options.Secure = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;

    options.OnAppendCookie = ctx => AdjustSameSite(ctx.CookieOptions, builder.Environment);
    options.OnDeleteCookie = ctx => AdjustSameSite(ctx.CookieOptions, builder.Environment);
});

// ===================== Auth (Cookie) =====================
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.AccessDeniedPath = "/Auth/Denied";
        options.ExpireTimeSpan = TimeSpan.FromDays(3);
        options.SlidingExpiration = true;

        options.Cookie.Name = "NF.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;

        if (builder.Environment.IsDevelopment())
        {
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        }
        else
        {
            options.Cookie.SameSite = SameSiteMode.None;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        }
    });

builder.Services.AddAuthorization();

// ===================== Session =====================
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(60);
    options.Cookie.Name = "NF.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;

    if (builder.Environment.IsDevelopment())
    {
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    }
    else
    {
        options.Cookie.SameSite = SameSiteMode.None;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    }
});

// ===================== HttpClient (Nominatim) =====================
builder.Services.AddHttpClient("nominatim", client =>
{
    client.BaseAddress = new Uri("https://nominatim.openstreetmap.org/");
    client.Timeout = TimeSpan.FromSeconds(15);

    client.DefaultRequestHeaders.UserAgent.Clear();
    client.DefaultRequestHeaders.UserAgent.ParseAdd(
        "WedNightFury/1.0 (contact: hoainam1872004@gmail.com)");

    client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
    client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "vi-VN,vi;q=0.9,en;q=0.8");
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
})
.SetHandlerLifetime(TimeSpan.FromMinutes(5));

var app = builder.Build();

// ===================== Pipeline =====================
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

// ✅ CookiePolicy phải trước Session/Auth
app.UseCookiePolicy();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// ===================== Routes =====================
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// ===================== Helpers =====================
static void AdjustSameSite(CookieOptions options, IWebHostEnvironment env)
{
    if (env.IsDevelopment())
    {
        if (options.SameSite == SameSiteMode.None)
            options.SameSite = SameSiteMode.Lax;

        options.Secure = false;
    }
    else
    {
        options.SameSite = SameSiteMode.None;
        options.Secure = true;
    }
}
