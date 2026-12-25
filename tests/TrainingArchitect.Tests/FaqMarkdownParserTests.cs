using TrainingArchitect.Services;

namespace TrainingArchitect.Tests;

public class FaqMarkdownParserTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n")]
    public void Parse_returns_empty_document_for_missing_source(string? markdown)
    {
        var faq = FaqMarkdownParser.Parse(markdown);

        Assert.Empty(faq.Groups);
        Assert.Equal(string.Empty, faq.IntroHtml);
        Assert.False(faq.HasQuestions);
        Assert.True(faq.IsEmpty);
    }

    [Fact]
    public void Parse_maps_level_two_headings_to_groups_and_level_three_headings_to_questions()
    {
        const string markdown = """
            ## Getting started

            ### Who is it for?

            Cyclists who train with power.

            ### What do I need?

            An intervals.icu account.

            ## Planning

            ### Does it plan runs?

            Not yet.
            """;

        var faq = FaqMarkdownParser.Parse(markdown);

        Assert.True(faq.HasQuestions);
        Assert.Collection(
            faq.Groups,
            group =>
            {
                Assert.Equal("getting-started", group.Id);
                Assert.Equal("Getting started", group.TitleHtml);
                Assert.Collection(
                    group.Items,
                    item =>
                    {
                        Assert.Equal("who-is-it-for", item.Id);
                        Assert.Equal("Who is it for?", item.QuestionHtml);
                        Assert.Equal("<p>Cyclists who train with power.</p>", item.AnswerHtml.Trim());
                    },
                    item => Assert.Equal("what-do-i-need", item.Id));
            },
            group =>
            {
                Assert.Equal("planning", group.Id);
                Assert.Single(group.Items);
            });
    }

    [Fact]
    public void Parse_keeps_all_blocks_and_deeper_headings_inside_the_answer()
    {
        const string markdown = """
            ## Data

            ### Why is a ride missing?

            Two common reasons:

            - It came in through Strava.
            - Its load is below 20.

            #### Details

            See [The Workflow](/blog/workflow).

            ### Next question

            Next answer.
            """;

        var answer = FaqMarkdownParser.Parse(markdown).Groups[0].Items[0].AnswerHtml;

        Assert.Contains("<p>Two common reasons:</p>", answer);
        Assert.Contains("<li>It came in through Strava.</li>", answer);
        Assert.Contains("<h4", answer);
        Assert.Contains("<a href=\"/blog/workflow\">The Workflow</a>", answer);
        Assert.DoesNotContain("Next answer", answer);
    }

    [Fact]
    public void Parse_does_not_treat_headings_inside_code_blocks_as_questions()
    {
        const string markdown = """
            ### How do I tag a workout?

            ```
            ### not a question
            ```
            """;

        var faq = FaqMarkdownParser.Parse(markdown);

        var item = Assert.Single(Assert.Single(faq.Groups).Items);
        Assert.Contains("### not a question", item.AnswerHtml);
    }

    [Fact]
    public void Parse_puts_questions_without_a_group_into_an_untitled_group()
    {
        var faq = FaqMarkdownParser.Parse("### First question\n\nAnswer.");

        var group = Assert.Single(faq.Groups);
        Assert.Equal(string.Empty, group.TitleHtml);
        Assert.Equal(string.Empty, group.Id);
        Assert.Single(group.Items);
    }

    [Fact]
    public void Parse_separates_page_intro_and_group_intro_from_answers()
    {
        const string markdown = """
            Start here.

            ## Planning

            About planning.

            ### Which week gets planned?

            The current one.
            """;

        var faq = FaqMarkdownParser.Parse(markdown);

        Assert.Equal("<p>Start here.</p>", faq.IntroHtml.Trim());
        var group = Assert.Single(faq.Groups);
        Assert.Equal("<p>About planning.</p>", group.IntroHtml.Trim());
        Assert.Equal("<p>The current one.</p>", Assert.Single(group.Items).AnswerHtml.Trim());
    }

    [Fact]
    public void Parse_creates_unique_ascii_ids()
    {
        const string markdown = """
            ## Limits

            ### Limits

            First.

            ### Is it **free**? Über-Größe & W′

            Second.

            ### ???

            Third.
            """;

        var items = FaqMarkdownParser.Parse(markdown).Groups[0].Items;

        Assert.Equal("limits-2", items[0].Id);
        Assert.Equal("is-it-free-uber-gro-e-w", items[1].Id);
        Assert.Equal("Is it <strong>free</strong>? Über-Größe &amp; W′", items[1].QuestionHtml);
        Assert.Equal("question", items[2].Id);
    }

    [Fact]
    public void Parse_keeps_question_ids_unique_against_headings_inside_answers()
    {
        const string markdown = """
            ### Why is a ride missing?

            #### Details

            Text.

            ### Details

            More text.
            """;

        var items = FaqMarkdownParser.Parse(markdown).Groups[0].Items;

        Assert.Equal("details", items[1].Id);
        Assert.Contains("<h4 id=\"details-2\">Details</h4>", items[0].AnswerHtml);
    }

    [Fact]
    public void Parse_renders_footnotes_outside_of_answers()
    {
        const string markdown = """
            ### First question

            Answer with a note.[^1]

            ### Second question

            Other answer.

            [^1]: The note.
            """;

        var faq = FaqMarkdownParser.Parse(markdown);
        var items = faq.Groups[0].Items;

        Assert.Contains("The note.", faq.FootnotesHtml);
        Assert.DoesNotContain("The note.", items[0].AnswerHtml);
        Assert.DoesNotContain("The note.", items[1].AnswerHtml);
        Assert.False(faq.IsEmpty);
    }

    [Fact]
    public void Parse_does_not_emit_raw_html_from_the_source()
    {
        const string markdown = """
            Intro <img src=x onerror="alert(1)">

            ## Group <script>alert(2)</script>

            ### Question <b onclick="alert(3)">bold</b>

            <script>alert(4)</script>

            Text with <a href="javascript:alert(5)" onmouseover="alert(6)">inline html</a>.
            """;

        var faq = FaqMarkdownParser.Parse(markdown);
        var group = Assert.Single(faq.Groups);
        var item = Assert.Single(group.Items);
        var html = faq.IntroHtml + group.TitleHtml + item.QuestionHtml + item.AnswerHtml;

        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("<img", html);
        Assert.DoesNotContain("<b ", html);
        Assert.DoesNotContain("<a ", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public void Parse_ignores_generic_attributes_in_the_source()
    {
        const string markdown = """
            Intro {#details}

            ### Details

            #### More {onclick="alert(1)"}

            Text. {.lead #details}
            """;

        var faq = FaqMarkdownParser.Parse(markdown);
        var item = Assert.Single(Assert.Single(faq.Groups).Items);
        var html = faq.IntroHtml + item.AnswerHtml;

        Assert.Equal("details", item.Id);
        Assert.DoesNotContain("onclick=", html.Replace("onclick=&quot;", string.Empty));
        Assert.DoesNotContain("id=\"details\"", html);
        Assert.DoesNotContain("class=\"lead\"", html);
    }

    [Fact]
    public void Parse_without_headings_returns_only_an_intro()
    {
        var faq = FaqMarkdownParser.Parse("Coming soon.");

        Assert.Empty(faq.Groups);
        Assert.False(faq.HasQuestions);
        Assert.Equal("<p>Coming soon.</p>", faq.IntroHtml.Trim());
    }
}
