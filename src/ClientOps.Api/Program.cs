using System.Text;
using ClientOps.Api;
using ClientOps.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Structured single-line console logging (Serilog-style key=value scopes
// without an extra package): the platform log collector indexes stdout.
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.TimestampFormat = "yyyy-MM-dd HH:mm:ss ";
    options.IncludeScopes = true;
});

// --- Services ---------------------------------------------------------------
// Azure OpenAI is optional: with endpoint+key the assistant rephrases
// retrieved context with the model; without keys it runs fully offline on
// local TF-IDF retrieval and extractive answers.
var azure = builder.Configuration.GetSection("AzureOpenAI");
var endpoint = azure["Endpoint"];
var apiKey = azure["ApiKey"];
var useAzure = !string.IsNullOrWhiteSpace(endpoint) && !string.IsNullOrWhiteSpace(apiKey);

builder.Services.AddSingleton<InMemoryStore>();
builder.Services.AddSingleton<IngestionService>();
builder.Services.AddSingleton(sp => new AssistantService(
    sp.GetRequiredService<InMemoryStore>(),
    sp.GetRequiredService<ILogger<AssistantService>>(),
    endpoint, apiKey, azure["ChatDeployment"]));
builder.Services.AddSingleton<EvalService>();

// --- JWT auth -----------------------------------------------------------------
// Dev defaults keep the demo runnable from any working directory; real
// deployments override Jwt__Key from the secret vault.
var jwtKey = builder.Configuration["Jwt:Key"] ?? "dev-only-change-me-in-production-32chars!";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "clientops",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "clientops",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        };
    });
builder.Services.AddAuthorization();

// --- API plumbing ---------------------------------------------------------------
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseMiddleware<ExceptionMiddleware>();
app.UseMiddleware<RequestMetricsMiddleware>();
app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    azureOpenAI = useAzure,
    version = "1.0.0",
}));

// Seed the messy sample dataset so the dashboard has data immediately.
var store = app.Services.GetRequiredService<InMemoryStore>();
if (store.Datasets.Count == 0)
    app.Services.GetRequiredService<IngestionService>().IngestSample();

app.Logger.LogInformation("Client Deployment Platform API started. AzureOpenAI={AzureOpenAI}", useAzure);
app.Run();
