using System.Text.Json;
using System.Text.Json.Serialization;
using Herring.Application;
using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Storage;
using Herring.Infrastructure;
using Herring.Infrastructure.Storage;
using Herring.Web.Api;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

const string apiTitle = "Herring API";

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = apiTitle;
        return Task.CompletedTask;
    });
});
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new ScreeningOperatorJsonConverter());
    options.SerializerOptions.Converters.Add(
        new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
});
builder.Services.AddApplication();
builder.Services.AddEndpoints();
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
var connectionString = builder.Configuration.GetConnectionString("Database");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "ConnectionStrings:Database is not configured. Run 'mise run setup' or set it via 'dotnet user-secrets' or the ConnectionStrings__Database environment variable.");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddScoped<IApplicationDbContext>(
    services => services.GetRequiredService<AppDbContext>());
builder.Services.Configure<PrivateFileStorageOptions>(
    builder.Configuration.GetSection(PrivateFileStorageOptions.SectionName));
builder.Services.AddSingleton<IPrivateFileStorage, PrivateFileStorage>();
builder.Services.AddHostedService<FileDeletionSweeper>();
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 100 * 1024 * 1024;
});
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 100 * 1024 * 1024;
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseSecurityBoundaries();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options => options.Title = apiTitle);

    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var fileStorage = scope.ServiceProvider.GetRequiredService<IPrivateFileStorage>();
    var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
    await dbContext.Database.MigrateAsync();
    await dbContext.SeedAsync(fileStorage, timeProvider);
}

app.MapEndpoints();

app.Run();

