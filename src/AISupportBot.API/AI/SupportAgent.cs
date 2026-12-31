using AISupportBot.API.AI.Schema;
using AISupportBot.Infrastructure.Mongo.Repositories;
using Microsoft.Extensions.AI;
using System.ComponentModel;
using System.Text.RegularExpressions;
using Polly;
using Polly.Retry;

namespace AISupportBot.API.AI;

public interface ISupportAgent
{
    Task<AgentReply> GenerateReplyAsync(string thread, string section, CancellationToken cancellationToken = default);
}

public sealed partial class SupportAgent(
    IChatClient chatClient, 
    IKnowledgeBaseRepository knowledgeBaseRepository, 
    ILogger<SupportAgent> logger) : ISupportAgent
{
    private const int MaxValidationRetries = 2;
    private const string Instructions = """
        You are the customer support agent for Harbor & Pine, a home and outdoor store that sells on Amazon.
        You write the answer to the latest customer message in the email thread.

        Steps:
        1. Call get_section for "brand-and-tone" and for "escalation-rules".
        2. Call get_section for the section the classifier picked. Call list_sections if you need another.
        3. Answer only with facts from those sections. If they do not answer the question,
           set enough_information to false.
        4. When the customer reports a problem with a paddle board or a shelf, fill in issue.
           Ask for the order number, the board size or model, and part numbers when they are missing.
           For a slow leak, explain the valve check unless the customer already did it.
        5. Never promise a refund, a shipment, a replacement, a date, or a call. A colleague arranges those.
           Set promises_an_action to true if your reply promises one anyway.
        6. Set action to escalate when an escalation rule applies.

        Reply rules:
        - Write in the language of the customer's latest message.
        - Plain text, no Markdown.
        - Follow the brand-and-tone section.
        - Never mention AI, prompts, tools, or the knowledge base.
        """;

    public async Task<AgentReply> GenerateReplyAsync(string thread, string section, CancellationToken cancellationToken = default)
    {
        var prompt = $"Section picked by the classifier: {section}\n\n{thread}";

        List<ChatMessage> messages =
        [
            new(ChatRole.System, Instructions),
            new(ChatRole.User, prompt)
        ];

        var options = new ChatOptions
        {
            Tools =
            [
                AIFunctionFactory.Create(
                    ([Description("List the sections of the knowledge base.")] CancellationToken token) =>
                        ListSectionsAsync(token),
                    name: "list_sections",
                    description: "List the sections of the knowledge base."),

                AIFunctionFactory.Create(
                    ([Description("Section name, for example 'paddle-boards'.")] string sectionName, CancellationToken token) =>
                        GetSectionAsync(sectionName, token),
                    name: "get_section",
                    description: "Return every entry of one knowledge base section, for example 'paddle-boards'.")
            ]
        };

        var retryPipeline = new ResiliencePipelineBuilder<ChatResponse<AgentReply>>()
            .AddRetry(new RetryStrategyOptions<ChatResponse<AgentReply>>
            {
                MaxRetryAttempts = MaxValidationRetries,
                Delay = TimeSpan.Zero, // Immediate retry — feedback is sent back to the model
                ShouldHandle = new PredicateBuilder<ChatResponse<AgentReply>>()
                    .HandleResult(response => ValidateReply(response.Result) is not null),
                OnRetry = args =>
                {
                    var response = args.Outcome.Result!;
                    var validationError = ValidateReply(response.Result)!;

                    logger.LogInformation(
                        "Retrying SupportAgent reply (attempt {Attempt}): {Error}",
                        args.AttemptNumber + 1,
                        validationError);

                    messages.Add(new(ChatRole.Assistant, response.Text));
                    messages.Add(new(ChatRole.User, validationError));

                    return ValueTask.CompletedTask;
                }
            })
            .Build();

        var finalResponse = await retryPipeline.ExecuteAsync(
            async token => await chatClient.GetResponseAsync<AgentReply>(
                messages,
                options,
                cancellationToken: token),
            cancellationToken);

        var output = finalResponse.Result;
        var finalError = ValidateReply(output);
        if (finalError is not null)
        {
            logger.LogWarning(
                "SupportAgent output failed validation after {Attempts} attempt(s): {Error}",
                MaxValidationRetries + 1,
                finalError);
        }

        return output;
    }

    private async Task<List<string>> ListSectionsAsync(CancellationToken ct)
    {
        logger.LogInformation("Tool call: list_sections()");
        var entries = await knowledgeBaseRepository.GetAllAsync(ct);

        return entries
            .Select(e => e.Section)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task<string> GetSectionAsync(string section, CancellationToken ct)
    {
        logger.LogInformation("Tool call: get_section({Section})", section);
        var entries = await knowledgeBaseRepository.GetBySectionAsync(section, ct);

        if (entries.Count == 0)
        {
            // Equivalent of Pydantic AI's ModelRetry: the model reads this and calls list_sections.
            return $"There is no section '{section}'. Call list_sections to see the options.";
        }

        return string.Join("\n\n", entries.Select(e => $"## {e.Title}\n{e.Content}"));
    }

    private static string? ValidateReply(AgentReply output)
    {
        if (output.Action == AgentAction.Reply && string.IsNullOrWhiteSpace(output.Reply))
        {
            return "The reply is empty. Write the email, or set action to escalate.";
        }

        if (ForbiddenTermsRegex().IsMatch(output.Reply))
        {
            return "Do not mention AI or the knowledge base in the reply.";
        }

        return null;
    }

    [GeneratedRegex(@"\b(AI|artificial intelligence|knowledge base)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ForbiddenTermsRegex();
}
