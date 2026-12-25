using TrainingArchitect.Core.Interfaces;
using TrainingArchitect.Core.Models;

namespace TrainingArchitect.Endpoints;

/// <summary>
/// Minimal API endpoints for <see cref="FaqContent"/> — used by the WASM admin client.
/// </summary>
public static class FaqEndpoints
{
    /// <summary>Maps the owner-only endpoints for reading and saving the FAQ source.</summary>
    /// <param name="app">The endpoint route builder.</param>
    /// <returns>The same endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapFaqEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/faq")
            .RequireAuthorization(p => p.RequireRole("SiteAdmin"));

        group.MapGet("/", async (IFaqRepository repo) =>
        {
            var faq = await repo.GetOrCreateAsync();
            return Results.Ok(faq);
        });

        group.MapPut("/", async (FaqContent faq, IFaqRepository repo) =>
        {
            // The FAQ is a singleton: never let a client create a second document.
            faq.Id = FaqContent.DocumentId;
            var saved = await repo.UpsertAsync(faq);
            return Results.Ok(saved);
        });

        return app;
    }
}
