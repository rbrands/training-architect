namespace TrainingArchitect.Core.Models;

/// <summary>
/// Singleton document that holds the Markdown source of the public FAQ page.
/// </summary>
public class FaqContent : CosmosDocument
{
    /// <summary>The fixed document ID of the singleton FAQ document.</summary>
    public const string DocumentId = "faq";

    /// <inheritdoc/>
    public override string Type => "faq";

    /// <summary>
    /// Gets or sets the FAQ source. Level-2 headings start a group, level-3 headings
    /// are questions, and everything below a question is its answer.
    /// </summary>
    public string Markdown { get; set; } = string.Empty;
}
