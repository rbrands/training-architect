using TrainingArchitect.Core.Models;

namespace TrainingArchitect.Core.Interfaces;

/// <summary>
/// Repository interface for the singleton <see cref="FaqContent"/> document.
/// </summary>
public interface IFaqRepository : IRepository<FaqContent>
{
    /// <summary>
    /// Returns the existing FAQ document, or a new empty one if none exists yet.
    /// The empty document is not persisted until it is saved with
    /// <see cref="IRepository{T}.UpsertAsync"/>.
    /// </summary>
    Task<FaqContent> GetOrCreateAsync();
}
