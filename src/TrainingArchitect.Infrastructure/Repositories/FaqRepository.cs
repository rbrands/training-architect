using TrainingArchitect.Core.Interfaces;
using TrainingArchitect.Core.Models;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;

namespace TrainingArchitect.Infrastructure.Repositories;

/// <summary>
/// Cosmos DB repository for the singleton <see cref="FaqContent"/> document.
/// </summary>
public class FaqRepository(CosmosClient client, IConfiguration configuration)
    : CosmosRepository<FaqContent>(client, configuration), IFaqRepository
{
    /// <inheritdoc/>
    public async Task<FaqContent> GetOrCreateAsync()
    {
        var existing = await GetByIdAsync(FaqContent.DocumentId);
        if (existing is not null)
            return existing;

        return await UpsertAsync(new FaqContent { Id = FaqContent.DocumentId });
    }
}
