using KopokopoSdk;
using KopokopoSdk.Interfaces;
using KopokopoSdk.Web.Models;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.WriteIndented = true;
    options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

builder.Services.Configure<KopokopoApiConfiguration>(options =>
{
    builder.Configuration.GetSection("KopokopoApiConfiguration").Bind(options);
});

// This sample must never send requests to the live API, including in Release builds.
builder.Services.AddHttpClient<IKopokopoClient, KopokopoClient>(client =>
{
    client.BaseAddress = new Uri("https://sandbox.kopokopo.com/");
    client.Timeout = TimeSpan.FromMinutes(10);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient("SandboxPayments", client =>
{
    client.BaseAddress = new Uri("https://sandbox.kopokopo.com/");
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
