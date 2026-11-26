using System.Text.RegularExpressions;
using Errify.ErrorAnalysis.Domain.Entities;
using Errify.ErrorAnalysis.Domain.Seed;
using Errify.SharedKernel.Domain;
using FluentAssertions;

namespace Errify.Tests.Unit.ErrorAnalysis;

[Trait("Category", "Unit")]
[Trait("Invariant", "INV-18")]
public sealed partial class StarterTaxonomyV1Tests
{
    private static readonly Regex UpperSnakeCaseRegex = UpperSnakeCasePattern();

    [Fact]
    public void StarterTaxonomyV1_ShouldContain38ValidUniqueErrorPatternsAndSkills()
    {
        IReadOnlyCollection<Skill> skills = StarterTaxonomyV1.Skills;
        IReadOnlyCollection<ErrorPattern> patterns = StarterTaxonomyV1.ErrorPatterns;

        skills.Should().NotBeEmpty();
        patterns.Should().HaveCount(38);

        skills.Select(static s => s.Id).Should().OnlyHaveUniqueItems();
        skills.Select(static s => s.Code).Should().OnlyHaveUniqueItems();

        patterns.Select(static p => p.Id).Should().OnlyHaveUniqueItems();
        patterns.Select(static p => p.Code).Should().OnlyHaveUniqueItems();

        foreach (Skill skill in skills)
        {
            skill.Should().BeAssignableTo<Entity>();
            skill.Id.Should().NotBeEmpty();
            UpperSnakeCaseRegex.IsMatch(skill.Code).Should().BeTrue($"Skill code '{skill.Code}' must be UPPER_SNAKE_CASE.");
            skill.NameVi.Should().NotBeNullOrWhiteSpace();
            skill.NameEn.Should().NotBeNullOrWhiteSpace();
            skill.Category.Should().NotBeNullOrWhiteSpace();
            skill.IsActive.Should().BeTrue();
        }

        var validSkillIds = skills.Select(static s => s.Id).ToHashSet();

        foreach (ErrorPattern pattern in patterns)
        {
            pattern.Should().BeAssignableTo<Entity>();
            pattern.Id.Should().NotBeEmpty();
            UpperSnakeCaseRegex.IsMatch(pattern.Code).Should().BeTrue($"ErrorPattern code '{pattern.Code}' must be UPPER_SNAKE_CASE.");
            pattern.Code.Should().NotBe("UNCLASSIFIED");
            pattern.NameVi.Should().NotBeNullOrWhiteSpace();
            pattern.NameEn.Should().NotBeNullOrWhiteSpace();
            pattern.DescriptionVi.Should().NotBeNullOrWhiteSpace();
            pattern.DescriptionEn.Should().NotBeNullOrWhiteSpace();
            pattern.Severity.Should().BeInRange(1, 3);
            pattern.Version.Should().Be(1);
            pattern.IsActive.Should().BeTrue();
            pattern.SkillIds.Should().NotBeEmpty($"ErrorPattern '{pattern.Code}' must link to at least one Skill.");
            pattern.SkillIds.Should().OnlyContain(
                skillId => validSkillIds.Contains(skillId),
                $"ErrorPattern '{pattern.Code}' references unknown SkillId.");
        }
    }

    [Fact]
    public void StarterTaxonomyV1_ShouldIncludeRequiredCoreVietnameseLearnerPatterns()
    {
        var codes = StarterTaxonomyV1.ErrorPatterns
            .Select(static p => p.Code)
            .ToHashSet(StringComparer.Ordinal);

        string[] requiredExampleCodes =
        [
            "THIRD_PERSON_S_MISSING",
            "PERFECT_VS_PAST_SIMPLE",
            "FOR_SINCE_CONFUSION",
            "ARTICLE_MISSING",
            "WORD_FORM_ERROR",
            "COLLOCATION_ERROR",
            "ED_ING_ADJECTIVE_CONFUSION",
            "SPELLING_ERROR"
        ];

        codes.Should().Contain(requiredExampleCodes);
        codes.Should().NotContain("UNCLASSIFIED");
    }

    [Fact]
    public void StarterTaxonomyV1_ShouldUseDeterministicIdentifiers()
    {
        Guid firstSkillId = StarterTaxonomyV1.Skills.First().Id;
        Guid secondReadSkillId = StarterTaxonomyV1.Skills.First().Id;
        Guid firstPatternId = StarterTaxonomyV1.ErrorPatterns.First().Id;
        Guid secondReadPatternId = StarterTaxonomyV1.ErrorPatterns.First().Id;

        firstSkillId.Should().Be(secondReadSkillId);
        firstPatternId.Should().Be(secondReadPatternId);
    }

    [Theory]
    [InlineData("UNCLASSIFIED")]
    [InlineData("unclassified")]
    [InlineData("lower_case")]
    [InlineData("MixedCase")]
    [InlineData("123_STARTS_WITH_DIGIT")]
    [InlineData("INVALID-HYPHEN")]
    [InlineData("")]
    public void ErrorPattern_WithForbiddenOrNonUpperSnakeCaseCode_ShouldBeRejected(string invalidCode)
    {
        Guid validSkillId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        Action act = () => _ = new ErrorPattern(
            Guid.NewGuid(),
            invalidCode,
            "Tên lỗi",
            "Error name",
            "Mô tả lỗi",
            "Error description",
            severity: 2,
            version: 1,
            [validSkillId]);

        act.Should().Throw<Exception>();
    }

    [Fact]
    public void ErrorPattern_WithInvalidSeverityVersionOrMissingSkills_ShouldBeRejected()
    {
        Guid validSkillId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        Action lowSeverity = () => _ = new ErrorPattern(
            Guid.NewGuid(), "VALID_CODE", "Tên", "Name", "Mô tả", "Desc", 0, 1, [validSkillId]);
        Action highSeverity = () => _ = new ErrorPattern(
            Guid.NewGuid(), "VALID_CODE", "Tên", "Name", "Mô tả", "Desc", 4, 1, [validSkillId]);
        Action invalidVersion = () => _ = new ErrorPattern(
            Guid.NewGuid(), "VALID_CODE", "Tên", "Name", "Mô tả", "Desc", 2, 0, [validSkillId]);
        Action noSkills = () => _ = new ErrorPattern(
            Guid.NewGuid(), "VALID_CODE", "Tên", "Name", "Mô tả", "Desc", 2, 1, []);
        Action emptyDescription = () => _ = new ErrorPattern(
            Guid.NewGuid(), "VALID_CODE", "Tên", "Name", "   ", "Desc", 2, 1, [validSkillId]);

        lowSeverity.Should().Throw<Exception>();
        highSeverity.Should().Throw<Exception>();
        invalidVersion.Should().Throw<Exception>();
        noSkills.Should().Throw<Exception>();
        emptyDescription.Should().Throw<Exception>();
    }

    [Theory]
    [InlineData("bad_code")]
    [InlineData("1_BAD")]
    [InlineData("")]
    public void Skill_WithInvalidCode_ShouldBeRejected(string invalidCode)
    {
        Action act = () => _ = new Skill(
            Guid.NewGuid(),
            invalidCode,
            "Kỹ năng",
            "Skill",
            "Grammar");

        act.Should().Throw<Exception>();
    }

    [GeneratedRegex("^[A-Z][A-Z0-9_]*$", RegexOptions.Compiled)]
    private static partial Regex UpperSnakeCasePattern();
}
