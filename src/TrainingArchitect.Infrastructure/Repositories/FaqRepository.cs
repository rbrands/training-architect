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
        // Reading never writes: the public page calls this, and persisting an empty default here
        // could overwrite content that the owner saves at the same moment.
        return await GetByIdAsync(FaqContent.DocumentId)
            ?? new FaqContent { Id = FaqContent.DocumentId };
    }
}
