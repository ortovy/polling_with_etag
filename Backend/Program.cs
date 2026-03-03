using Backend.Models;
using Backend.Services;

var builder = WebApplication.CreateBuilder(args);

// Add CORS policy for Frontend
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("http://localhost:3000") // Frontend origin
            .AllowAnyMethod()
            .WithHeaders("If-Match", "If-None-Match", "Content-Type", "Accept")
            .WithExposedHeaders("ETag", "etag"); // Expose ETag header to client
    });
});

// Configure MongoDB
builder.Services.Configure<MissionDatabaseSettings>(
    builder.Configuration.GetSection("MissionDatabase"));

builder.Services.AddSingleton<MissionService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthorization();
app.MapControllers();

app.Run();
