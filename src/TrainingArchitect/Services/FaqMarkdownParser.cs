using System.Globalization;
using System.Text;
using Markdig;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.GenericAttributes;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace TrainingArchitect.Services;

/// <summary>A parsed FAQ page: optional introduction followed by groups of questions.</summary>
/// <param name="IntroHtml">HTML rendered from content above the first heading; empty when absent.</param>
/// <param name="Groups">The question groups in document order.</param>
/// <param name="FootnotesHtml">HTML of the document-wide footnote list; empty when the source has no footnotes.</param>
public sealed record FaqDocument(string IntroHtml, IReadOnlyList<FaqGroup> Groups, string FootnotesHtml)
{
    /// <summary>Gets a value indicating whether the document has no content to show at all.</summary>
    public bool IsEmpty => Groups.Count == 0 && IntroHtml.Length == 0 && FootnotesHtml.Length == 0;


    /// <summary>Gets a value indicating whether the document contains at least one question.</summary>
    public bool HasQuestions => Groups.Any(group => group.Items.Count > 0);
}

/// <summary>A group of questions under one level-2 heading.</summary>
/// <param name="Id">Anchor ID of the group heading; empty for questions that precede the first group.</param>
/// <param name="TitleHtml">HTML of the group heading; empty for questions that precede the first group.</param>
/// <param name="IntroHtml">HTML rendered from content between the group heading and its first question.</param>
/// <param name="Items">The questions of the group in document order.</param>
public sealed record FaqGroup(string Id, string TitleHtml, string IntroHtml, IReadOnlyList<FaqItem> Items);

/// <summary>One question with its answer.</summary>
/// <param name="Id">Unique anchor ID derived from the question text.</param>
/// <param name="QuestionHtml">HTML of the question (inline formatting only).</param>
/// <param name="AnswerHtml">HTML of the answer.</param>
public sealed record FaqItem(string Id, string QuestionHtml, string AnswerHtml);

/// <summary>
/// Turns the FAQ Markdown source into groups and questions for the accordion view.
/// </summary>
/// <remarks>
/// Convention: a level-2 heading (<c>##</c>) starts a group, a level-3 heading (<c>###</c>)
/// is a question, and everything up to the next level-2 or level-3 heading is the answer.
/// Level-1 headings are treated like group headings; deeper headings stay part of the answer.
/// Raw HTML in the source is not rendered as markup.
/// </remarks>
public static class FaqMarkdownParser
{
    private const int GroupLevel = 2;
    private const int QuestionLevel = 3;

    // Raw HTML is disabled: the FAQ only needs Markdown, and its output is emitted unencoded
    // on a public page. HTML tags in the source are shown as text instead of being executed.
    // Generic attributes ("{#id .class onclick=...}") are removed for the same reason, and so
    // that the source cannot set IDs that collide with the question anchors.
    private static readonly MarkdownPipeline Pipeline = CreatePipeline();

    /// <summary>Parses the FAQ Markdown source.</summary>
    /// <param name="markdown">The Markdown source; may be <see langword="null"/> or empty.</param>
    /// <returns>The parsed document. It has no groups when the source contains no headings.</returns>
    public static FaqDocument Parse(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return new FaqDocument(string.Empty, [], string.Empty);
        }

        var document = Markdown.Parse(markdown, Pipeline);
        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        var headingIds = AssignUniqueIds(document, usedIds);
        var groups = new List<GroupBuilder>();
        var intro = new StringBuilder();
        var footnotes = new StringBuilder();
        GroupBuilder? group = null;
        ItemBuilder? item = null;

        foreach (var block in document)
        {
            if (block is HeadingBlock { Level: <= GroupLevel } groupHeading)
            {
                var title = RenderInline(groupHeading);
                group = new GroupBuilder(headingIds[groupHeading], title);
                groups.Add(group);
                item = null;
                continue;
            }

            if (block is HeadingBlock { Level: QuestionLevel } questionHeading)
            {
                if (group is null)
                {
                    group = new GroupBuilder(string.Empty, string.Empty);
                    groups.Add(group);
                }

                item = new ItemBuilder(headingIds[questionHeading], RenderInline(questionHeading));
                group.Items.Add(item);
                continue;
            }

            if (block is FootnoteGroup)
            {
                // Markdig collects all footnote definitions into one trailing block. It belongs to
                // the whole page, not to the answer that happens to come last.
                footnotes.Append(RenderBlock(block));
                continue;
            }

            var target = item?.Answer ?? group?.Intro ?? intro;
            target.Append(RenderBlock(block));
        }

        return new FaqDocument(
            intro.ToString(),
            groups
                .Select(g => new FaqGroup(
                    g.Id,
                    g.TitleHtml,
                    g.Intro.ToString(),
                    g.Items.Select(i => new FaqItem(i.Id, i.QuestionHtml, i.Answer.ToString())).ToArray()))
                .ToArray(),
            footnotes.ToString());
    }

    /// <summary>
    /// Assigns anchor IDs to group and question headings first, then renames the IDs that
    /// Markdig generated for headings inside answers when they would collide with them.
    /// </summary>
    private static Dictionary<HeadingBlock, string> AssignUniqueIds(MarkdownDocument document, HashSet<string> usedIds)
    {
        var headingIds = new Dictionary<HeadingBlock, string>();

        foreach (var block in document)
        {
            if (block is HeadingBlock { Level: <= QuestionLevel } heading)
            {
                var fallback = heading.Level == QuestionLevel ? "question" : "group";
                headingIds[heading] = CreateId(ToPlainText(heading), fallback, usedIds);
            }
        }

        foreach (var heading in document.Descendants<HeadingBlock>())
        {
            if (headingIds.ContainsKey(heading))
            {
                continue;
            }

            var attributes = heading.TryGetAttributes();
            if (string.IsNullOrEmpty(attributes?.Id))
            {
                continue;
            }

            var baseId = attributes.Id;
            var id = baseId;
            for (var suffix = 2; !usedIds.Add(id); suffix++)
            {
                id = $"{baseId}-{suffix}";
            }

            attributes.Id = id;
        }

        return headingIds;
    }

    private static MarkdownPipeline CreatePipeline()
    {
        var builder = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .DisableHtml();
        builder.Extensions.TryRemove<GenericAttributesExtension>();
        return builder.Build();
    }

    private static string RenderBlock(Block block)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var renderer = new HtmlRenderer(writer);
        Pipeline.Setup(renderer);
        renderer.Render(block);
        writer.Flush();
        return writer.ToString();
    }

    private static string RenderInline(HeadingBlock heading)
    {
        if (heading.Inline is null)
        {
            return string.Empty;
        }

        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var renderer = new HtmlRenderer(writer);
        Pipeline.Setup(renderer);
        renderer.WriteChildren(heading.Inline);
        writer.Flush();
        return writer.ToString().Trim();
    }

    private static string ToPlainText(HeadingBlock heading)
    {
        if (heading.Inline is null)
        {
            return string.Empty;
        }

        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var renderer = new HtmlRenderer(writer)
        {
            EnableHtmlForInline = false,
            EnableHtmlEscape = false
        };
        renderer.WriteChildren(heading.Inline);
        writer.Flush();
        return writer.ToString();
    }

    private static string CreateId(string text, string fallback, HashSet<string> usedIds)
    {
        var builder = new StringBuilder(text.Length);
        var pendingDash = false;

        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (character is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
            {
                AppendWithDash(character);
            }
            else if (character is >= 'A' and <= 'Z')
            {
                AppendWithDash(char.ToLowerInvariant(character));
            }
            else
            {
                pendingDash = builder.Length > 0;
            }
        }

        var baseId = builder.Length > 0 ? builder.ToString() : fallback;
        var id = baseId;
        for (var suffix = 2; !usedIds.Add(id); suffix++)
        {
            id = $"{baseId}-{suffix}";
        }

        return id;

        void AppendWithDash(char character)
        {
            if (pendingDash)
            {
                builder.Append('-');
                pendingDash = false;
            }

            builder.Append(character);
        }
    }

    private sealed class GroupBuilder(string id, string titleHtml)
    {
        public string Id { get; } = id;

        public string TitleHtml { get; } = titleHtml;

        public StringBuilder Intro { get; } = new();

        public List<ItemBuilder> Items { get; } = [];
    }

    private sealed class ItemBuilder(string id, string questionHtml)
    {
        public string Id { get; } = id;

        public string QuestionHtml { get; } = questionHtml;

        public StringBuilder Answer { get; } = new();
    }
}
