var builder = WebApplication.CreateBuilder(args);

// Rute i adrese servisa iz konfiguracije (appsettings.json lokalno, env promenljive u Docker-u)
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "ingress" }));

// Sve ostalo prosleđuje YARP po rutama; putanje kojih nema u rutama (npr. /internal/...) vraćaju 404
app.MapReverseProxy();

app.Run();