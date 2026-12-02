using Liturg.Modules.Liturgy.Api;
using Liturg.Modules.Liturgy.Infrastructure;
using Liturg.Modules.Rosary.Api;
using Liturg.Modules.Rosary.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLiturgyInfrastructure();
builder.Services.AddRosaryInfrastructure();

var app = builder.Build();

app.MapGet("/", () => "Hello World!");
app.MapLiturgyEndpoints();
app.MapRosaryEndpoints();

app.Run();

/// <summary>
/// Ponto de entrada exposto para testes de integração.
/// </summary>
public partial class Program;