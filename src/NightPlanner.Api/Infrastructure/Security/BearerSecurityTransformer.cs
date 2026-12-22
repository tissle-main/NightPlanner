using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace NightPlanner.Api.Infrastructure.Security;

internal sealed class BearerSecurityTransformer : IOpenApiDocumentTransformer
{
    #region IOpenApiDocumentTransformer
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        OpenApiSecurityScheme scheme = new()
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
        };
        document.AddComponent<IOpenApiSecurityScheme>(JwtBearerDefaults.AuthenticationScheme, scheme);
        OpenApiSecurityRequirement requirement = new()
        {
            [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, document)] = [],
        };
        document.Security = [requirement];
        return Task.CompletedTask;
    }
    #endregion
}