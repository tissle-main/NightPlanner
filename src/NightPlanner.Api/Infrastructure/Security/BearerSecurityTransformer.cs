using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace NightPlanner.Api.Infrastructure.Security;

/// <summary>Adds bearer authentication to the OpenAPI document.</summary>
internal sealed class BearerSecurityTransformer : IOpenApiDocumentTransformer
{
    #region IOpenApiDocumentTransformer
    /// <summary>Describes the scheme and requires it for the operations.</summary>
    /// <param name="document">Document to complete.</param>
    /// <param name="context">Context of the document being generated.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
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