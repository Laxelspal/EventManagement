using EventManagement.Application;
using EventManagement.Extensions;
using EventManagement.Infrastructure;
using EventManagement.Middleware;
using EventManagement.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddWebApiServices(builder.Configuration, builder.Environment)
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddJwtAuthentication(builder.Configuration)
    .AddAppAuthorization()
    .AddOpenApiWithJwt();

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseDevelopmentOpenApi();
}

app.UseHttpsRedirection();
app.UseCors(CorsOptions.PolicyName);
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program { }
