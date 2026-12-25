using TrainingArchitect.Core.Models;

namespace TrainingArchitect.Core.Interfaces;

/// <summary>
/// Repository interface for the singleton <see cref="FaqContent"/> document.
/// </summary>
public interface IFaqRepository : IRepository<FaqContent>
{
    /// <summary>
    /// Returns the existing FAQ document, or creates and persists an
    /// empty one if none exists yet.
    /// </summary>
    Task<FaqContent> GetOrCreateAsync();
}
