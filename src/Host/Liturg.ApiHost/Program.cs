using Liturg.Modules.Liturgy.Api;
using Liturg.Modules.Liturgy.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLiturgyInfrastructure();

var app = builder.Build();

app.MapGet("/", () => "Hello World!");
app.MapLiturgyEndpoints();

app.Run();

/// <summary>
/// Ponto de entrada exposto para testes de integração.
/// </summary>
public partial class Program;