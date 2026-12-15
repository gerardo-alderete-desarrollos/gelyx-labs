namespace GelyxLabs.Api.Endpoints;

using GelyxLabs.Api.Authorization;
using GelyxLabs.Api.Common;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.Catalog;
using GelyxLabs.Domain.Errors;
using Microsoft.AspNetCore.Mvc;

public sealed class CatalogEndpoints : IEndpointGroup
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("catalog").WithTags("Catalog");
        group.MapGet("", GetCatalogAsync).RequirePermission("settings.access").RequirePermission("settings.read");
        group.MapPut("", UpdateCatalogAsync).RequirePermission("settings.access").RequirePermission("settings.update");
        group.MapGet("public", GetPublicCatalogAsync).AllowAnonymous();
    }

    private static async Task<IResult> GetCatalogAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetCatalogQuery(), cancellationToken);
        return Results.Ok(result.Value.Select(ToResponse));
    }

    private static async Task<IResult> GetPublicCatalogAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetPublicCatalogQuery(), cancellationToken);
        var catalog = result.Value;
        return Results.Ok(new PublicCatalogResponse(
            catalog.Packages.Select(ToPublicResponse).ToArray(),
            catalog.Extras.Select(ToPublicResponse).ToArray(),
            catalog.SupportPlans.Select(ToPublicResponse).ToArray()));
    }

    private static async Task<IResult> UpdateCatalogAsync(
        [FromBody] UpdateCatalogRequest request,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        var items = (request.Items ?? [])
            .Select(item => new CatalogItemInput(item.Kind, item.Key, item.Name, item.Price, item.IsActive, item.SortOrder))
            .ToArray();
        var result = await dispatcher.Send(new UpdateCatalogCommand(items), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value.Select(ToResponse)) : CreateProblemResult(result.Error);
    }

    private static CatalogItemResponse ToResponse(CatalogItemDto item) =>
        new(item.Id, item.Kind, item.Key, item.Name, item.Price, item.IsActive, item.SortOrder);

    private static PublicCatalogEntryResponse ToPublicResponse(PublicCatalogEntryDto item) =>
        new(item.Id, item.Name, item.Price);

    private static IResult CreateProblemResult(Error error)
    {
        var statusCode = error.Code switch
        {
            "catalog_invalid" or "catalog_key_duplicated" or "catalog_package_required" =>
                StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status400BadRequest
        };
        return Results.Problem(statusCode: statusCode, title: error.Description,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}

public sealed record CatalogItemRequest(string Kind, string Key, string Name, decimal Price, bool IsActive, int SortOrder);
public sealed record UpdateCatalogRequest(IReadOnlyList<CatalogItemRequest>? Items);
public sealed record CatalogItemResponse(Guid Id, string Kind, string Key, string Name, decimal Price, bool IsActive, int SortOrder);
public sealed record PublicCatalogEntryResponse(string Id, string Name, decimal Price);
public sealed record PublicCatalogResponse(
    IReadOnlyList<PublicCatalogEntryResponse> Packages,
    IReadOnlyList<PublicCatalogEntryResponse> Extras,
    IReadOnlyList<PublicCatalogEntryResponse> SupportPlans);
