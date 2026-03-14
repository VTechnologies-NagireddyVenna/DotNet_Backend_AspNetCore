using System;
using System.Collections.Generic;
using Conduit;
using Conduit.Infrastructure;
using Conduit.Infrastructure.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi.Models;

var defaultDatabaseConnectionString = "Filename=realworld.db";
var defaultDatabaseProvider = "sqlite";

var builder = WebApplication.CreateBuilder(args);

var connectionString = Environment.GetEnvironmentVariable("DEFAULT_DATABASE_CONNECTION_STRING")
?? defaultDatabaseConnectionString;

var databaseProvider = Environment.GetEnvironmentVariable("DEFAULT_DATABASE_PROVIDER")
?? defaultDatabaseProvider;

builder.Services.AddDbContext<ConduitContext>(options =>
{
if (databaseProvider.ToLowerInvariant().Trim().Equals("sqlite", StringComparison.Ordinal))
{
options.UseSqlite(connectionString);
}
else if (databaseProvider.ToLowerInvariant().Trim().Equals("sqlserver", StringComparison.Ordinal))
{
options.UseSqlServer(connectionString);
}
else
{
throw new InvalidOperationException("Database provider unknown. Please check configuration");
}
});

builder.Services.AddLocalization(x => x.ResourcesPath = "Resources");

builder.Services.AddSwaggerGen(x =>
{
x.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
{
In = ParameterLocation.Header,
Description = "Please insert JWT with Bearer into field",
Name = "Authorization",
Type = SecuritySchemeType.ApiKey,
BearerFormat = "JWT"
});

x.SupportNonNullableReferenceTypes();

x.AddSecurityRequirement(new OpenApiSecurityRequirement
{
    {
        new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference
            {
                Type = ReferenceType.SecurityScheme,
                Id = "Bearer"
            }
        },
        Array.Empty<string>()
    }
});

x.SwaggerDoc("v1", new OpenApiInfo
{
    Title = "RealWorld API",
    Version = "v1"
});

x.CustomSchemaIds(s => s.FullName?.Replace("+", "."));
});

builder.Services.AddCors();

builder.Services
.AddMvc(opt =>
{
opt.Conventions.Add(new GroupByApiRootConvention());
opt.Filters.Add<ValidatorActionFilter>();
opt.EnableEndpointRouting = false;
})
.AddJsonOptions(opt =>
opt.JsonSerializerOptions.DefaultIgnoreCondition =
System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
);

builder.Services.AddConduit();
builder.Services.AddJwt();

var app = builder.Build();

app.Services.GetRequiredService<ILoggerFactory>().AddSerilogLogging();

app.UseMiddleware<ErrorHandlingMiddleware>();

app.UseCors(x => x.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());

app.UseAuthentication();

app.UseSwagger(c =>
{
c.RouteTemplate = "swagger/{documentName}/swagger.json";
});

app.UseSwaggerUI(c =>
{
c.SwaggerEndpoint("/swagger/v1/swagger.json", "RealWorld API V1");
});

app.UseMvc();

using (var scope = app.Services.CreateScope())
{
scope.ServiceProvider
.GetRequiredService<ConduitContext>()
.Database.EnsureCreated();
}

app.Run();