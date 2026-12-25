using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TrainingArchitect.Components.Pages;
using TrainingArchitect.Core.Interfaces;
using TrainingArchitect.Core.Models;

namespace TrainingArchitect.Tests;

public class FaqPageTests
{
    [Fact]
    public async Task Faq_page_renders_one_closed_accordion_per_question()
    {
        var html = await RenderAsync("## Planning\n\n### Does it plan runs?\n\nNot yet.\n\n### Which week?\n\nThe current one.");

        Assert.Contains("<h2 id=\"planning\" class=\"faq-group-title\">Planning</h2>", html);
        Assert.Contains("<details id=\"does-it-plan-runs\" class=\"faq-item\">", html);
        Assert.Contains("<details id=\"which-week\" class=\"faq-item\">", html);
        Assert.Contains("<p>Not yet.</p>", html);
        Assert.DoesNotContain("<details open", html);
        Assert.DoesNotContain("/admin/faq", html);
    }

    [Fact]
    public async Task Faq_page_shows_a_placeholder_while_no_questions_exist()
    {
        var html = await RenderAsync(string.Empty);

        Assert.Contains("No questions have been added yet.", html);
        Assert.DoesNotContain("<details", html);
    }

    [Fact]
    public async Task Faq_page_shows_a_group_introduction_before_any_question_exists()
    {
        var html = await RenderAsync("## Planning\n\nQuestions follow soon.");

        Assert.Contains("<p>Questions follow soon.</p>", html);
        Assert.DoesNotContain("No questions have been added yet.", html);
    }

    private static async Task<string> RenderAsync(string markdown)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IFaqRepository>(new StubFaqRepository(markdown));

        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, NullLoggerFactory.Instance);

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<Faq>(ParameterView.Empty);
            return output.ToHtmlString();
        });
    }

    private sealed class StubFaqRepository(string markdown) : IFaqRepository
    {
        private readonly FaqContent _content = new() { Id = FaqContent.DocumentId, Markdown = markdown };

        public Task<FaqContent> GetOrCreateAsync() => Task.FromResult(_content);

        public Task<FaqContent?> GetByIdAsync(string id) => Task.FromResult<FaqContent?>(_content);

        public Task<IReadOnlyList<FaqContent>> GetAllAsync() =>
            Task.FromResult<IReadOnlyList<FaqContent>>([_content]);

        public Task<FaqContent> UpsertAsync(FaqContent document) => Task.FromResult(document);

        public Task DeleteAsync(string id) => Task.CompletedTask;

        public Task<IReadOnlyList<FaqContent>> QueryAsync(Expression<Func<FaqContent, bool>> predicate) =>
            Task.FromResult<IReadOnlyList<FaqContent>>([_content]);
    }
}
