// =============================================================================
// Program.cs
// Description: Application entry point configuring services, DI, middleware,
//              and the HTTP pipeline for the Telemetry Platform API.
// Traces to L2-1.1 through L2-1.5.
// =============================================================================

using TelemetryPlatform.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Service registration
// ---------------------------------------------------------------------------

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Register Couchbase infrastructure services (L2-1.1, L2-1.3, L2-1.5)
builder.Services.AddTelemetryInfrastructure(builder.Configuration);

// ---------------------------------------------------------------------------
// App pipeline
// ---------------------------------------------------------------------------

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Make the implicit Program class accessible to WebApplicationFactory<Program> in integration tests
public partial class Program { }
