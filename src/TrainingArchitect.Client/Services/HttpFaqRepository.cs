using TrainingArchitect.Core.Interfaces;
using TrainingArchitect.Core.Models;
using System.Linq.Expressions;
using System.Net.Http.Json;

namespace TrainingArchitect.Client.Services;

/// <summary>
/// WebAssembly client implementation of <see cref="IFaqRepository"/>
/// that calls the <c>/api/faq</c> minimal API endpoints on the host server.
/// </summary>
public class HttpFaqRepository(HttpClient http) : IFaqRepository
{
    /// <inheritdoc/>
    public async Task<FaqContent> GetOrCreateAsync()
    {
        var result = await http.GetFromJsonAsync<FaqContent>("/api/faq");
        return result ?? new FaqContent { Id = FaqContent.DocumentId };
    }

    /// <inheritdoc/>
    public async Task<FaqContent> UpsertAsync(FaqContent document)
    {
        var response = await http.PutAsJsonAsync("/api/faq", document);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FaqContent>() ?? document;
    }

    /// <inheritdoc/>
    public async Task<FaqContent?> GetByIdAsync(string id) => await GetOrCreateAsync();

    /// <inheritdoc/>
    public async Task<IReadOnlyList<FaqContent>> GetAllAsync() => [await GetOrCreateAsync()];

    /// <inheritdoc/>
    public Task DeleteAsync(string id) =>
        throw new NotSupportedException("Deleting the FAQ document is not supported.");

    /// <inheritdoc/>
    public Task<IReadOnlyList<FaqContent>> QueryAsync(Expression<Func<FaqContent, bool>> predicate) =>
        throw new NotSupportedException("QueryAsync is not supported in the WASM client.");
}
