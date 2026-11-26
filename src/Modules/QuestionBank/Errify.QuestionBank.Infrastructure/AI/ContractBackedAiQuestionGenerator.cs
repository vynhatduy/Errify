using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Contracts;
using Errify.QuestionBank.Domain.Enums;

namespace Errify.QuestionBank.Infrastructure.AI;

internal sealed class ContractBackedAiQuestionGenerator : IAiQuestionGenerator
{
    private readonly IAiQuestionGeneratorContract _contractGenerator;

    public ContractBackedAiQuestionGenerator(IAiQuestionGeneratorContract contractGenerator)
    {
        _contractGenerator = contractGenerator;
    }

    public string ProviderName => _contractGenerator.ProviderName;

    public async Task<IReadOnlyList<GeneratedQuestionDraft>> GenerateAsync(
        AiQuestionGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var contractRequest = new AiQuestionGenerationContractRequest(
            request.ErrorPatternCode,
            request.ContentLevel.ToString(),
            request.Count,
            request.Topic);

        IReadOnlyList<AiGeneratedQuestionContract> generated = await _contractGenerator
            .GenerateAsync(contractRequest, cancellationToken)
            .ConfigureAwait(false);

        return generated
            .Select(item =>
            {
                ContentLevel parsedLevel = Enum.TryParse(item.ContentLevel, ignoreCase: true, out ContentLevel lvl)
                    ? lvl
                    : request.ContentLevel;

                List<AnswerOptionInput> options = item.Options
                    .Select(static o => new AnswerOptionInput(o.Text, o.IsCorrect))
                    .ToList();

                return new GeneratedQuestionDraft(
                    item.Content,
                    parsedLevel,
                    item.ExplanationVi,
                    options,
                    item.ErrorPatternCodes);
            })
            .ToList();
    }
}
