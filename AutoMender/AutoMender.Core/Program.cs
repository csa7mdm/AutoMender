using AutoMender.Core;
using AutoMender.Core.Workers;
using Microsoft.SemanticKernel; // For AddOpenAIChatCompletion extension

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Core Services
builder.Services.AddSingleton<ConfigurationService>();
builder.Services.AddSingleton<IncidentStore>();

// Add CORS - Configured for known frontend origins
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend",
        policy => policy.WithOrigins(
                            "http://localhost:5031",      // Local development
                            "http://localhost:5030",      // Alternative local port
                            "http://localhost:5110",      // start-dev.sh and launchSettings.json
                            "http://automender-web:80"    // Docker container
                        )
                        .AllowAnyMethod()
                        .AllowAnyHeader()
                        .AllowCredentials());
});

// Register AI Agent
builder.Services.AddSingleton<ICodeFixerAgent, CodeFixerAgent>();
// Start Kernel builder as singleton too or just let agent build it internally (Agent builds it internally now)

// Register Background Worker for RabbitMQ
builder.Services.AddHostedService<RabbitMQWorker>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowFrontend");

app.UseAuthorization();

app.MapControllers();

// Address comes from configuration: launchSettings.json or --urls locally (7071), port 8080 in the container image
app.Run();
