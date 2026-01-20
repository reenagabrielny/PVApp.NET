using Microsoft.EntityFrameworkCore;
using PVApp.NET.Data;
using PVApp.NET.Services;

var builder = WebApplication.CreateBuilder(args);

// Bind Kestrel for Linux
builder.WebHost.UseUrls("http://0.0.0.0:5000");

// Core services
builder.Services.AddHttpClient();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS (REGISTER BEFORE BUILD)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

// DB
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// Services
builder.Services.AddScoped<BCService>(); // NTLM
builder.Services.AddHttpClient<ShopifyService>();
builder.Services.AddHttpClient<ImageService>();

var app = builder.Build();

// Middleware
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");   // ✅ THIS WAS MISSING
app.UseAuthorization();

app.MapControllers();

// Ensure DB is created
using (var scope = app.Services.CreateScope())
{
    Directory.CreateDirectory("Data"); // ensure path exists
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

app.Run();
