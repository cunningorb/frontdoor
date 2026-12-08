using System.Text.Json;
using System.Text.Json.Serialization;
using Frontdoor.Api;
using Frontdoor.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<FrontdoorDbContext>(options =>
    FrontdoorDbContext.Configure(options, builder.Configuration.GetConnectionString("Frontdoor")
        ?? throw new InvalidOperationException("ConnectionStrings:Frontdoor is not set.")));
builder.Services.AddScoped<SubmissionCommands>();
builder.Services.AddSingleton<ISubmissionEventPublisher, LoggingEventPublisher>(); // MOCK: see LoggingEventPublisher

builder.Services.AddValidation();   // Checks [Required] and [MaxLength] on request bodies; 400 before any code runs
// Every error is RFC 9457 problem JSON, which the React client reads. Validation errors are keyed
// by C# property name ("Reason"); rename them to the JSON field names ("reason") the client sends.
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = context =>
{
    if (context.ProblemDetails is HttpValidationProblemDetails validation)
        validation.Errors = validation.Errors.ToDictionary(e => JsonNamingPolicy.CamelCase.ConvertName(e.Key), e => e.Value);
});
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddOpenApi();      // The document the React app's TypeScript types are generated from

// Enums travel as camelCase strings ("awaitingReview"), the same values as the TypeScript types.
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages(); // Bare 404s and 401s also become problem JSON
app.MapOpenApi();
app.MapSubmissionEndpoints();

app.Run();

public partial class Program; // Lets the tests start the API in memory (WebApplicationFactory)
