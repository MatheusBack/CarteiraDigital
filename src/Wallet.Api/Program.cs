using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;

using Scalar.AspNetCore;

using Wallet.Api.Auth;
using Wallet.Api.Endpoints;
using Wallet.Api.Http;
using Wallet.Application;
using Wallet.Infrastructure;
using Wallet.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var jwt = JwtSettings.From(builder.Configuration);
var admin = AdminSettings.From(builder.Configuration);

builder.Services.AddSingleton<TimeProvider>(new PostgresPrecisionTimeProvider());
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton(admin);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddWalletApplication();
builder.Services.AddWalletInfrastructure();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Mantém os nomes de claim do próprio token ("sub", "role") em vez de traduzi-los para URIs longas do .NET.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwt.CreateKey(),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = AuthClaims.Subject,
            RoleClaimType = AuthClaims.Role,
        };
    });

builder.Services.AddAuthorization(options =>
    options.AddPolicy(AuthPolicies.Admin, policy => policy.RequireClaim(AuthClaims.Role, AuthClaims.AdminRole)));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DatabaseConflictHandler>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)));
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<WalletDbContext>("postgres", tags: ["ready"]);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.Services.MigrateWalletDatabaseAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

app.MapAuthEndpoints();
app.MapAccountEndpoints();
app.MapTransferEndpoints();
app.MapAdminEndpoints();

await app.RunAsync();
