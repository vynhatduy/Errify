using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.ErrorAnalysis.Domain.Entities;

public sealed class ErrorPattern : Entity
{
    private readonly List<Guid> _skillIds = [];
    private readonly List<string> _skillCodes = [];

    private ErrorPattern()
    {
    }

    public ErrorPattern(
        Guid id,
        string code,
        string nameVi,
        string nameEn,
        string descriptionVi,
        string descriptionEn,
        int severity,
        int version,
        IEnumerable<Guid> skillIds,
        IEnumerable<string>? skillCodes = null,
        bool isActive = true)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("ErrorAnalysis.InvalidErrorPatternId", "ErrorPattern Id cannot be empty.");
        }

        Code = TaxonomyValidation.RequireValidCode(code, "ErrorAnalysis.ErrorPattern");
        NameVi = TaxonomyValidation.RequireNonEmptyText(nameVi, nameof(nameVi));
        NameEn = TaxonomyValidation.RequireNonEmptyText(nameEn, nameof(nameEn));
        DescriptionVi = TaxonomyValidation.RequireNonEmptyText(descriptionVi, nameof(descriptionVi));
        DescriptionEn = TaxonomyValidation.RequireNonEmptyText(descriptionEn, nameof(descriptionEn));

        if (severity is < 1 or > 3)
        {
            throw new DomainException("ErrorAnalysis.InvalidSeverity", "Severity must be between 1 and 3.");
        }

        if (version < 1)
        {
            throw new DomainException("ErrorAnalysis.InvalidVersion", "Version must be greater than or equal to 1.");
        }

        ArgumentNullException.ThrowIfNull(skillIds);
        List<Guid> normalizedSkillIds = skillIds.Distinct().ToList();
        if (normalizedSkillIds.Count == 0 || normalizedSkillIds.Any(static skillId => skillId == Guid.Empty))
        {
            throw new DomainException(
                "ErrorAnalysis.MissingLinkedSkill",
                "An error pattern must link to at least one valid skill.");
        }

        Severity = severity;
        Version = version;
        IsActive = isActive;
        _skillIds.AddRange(normalizedSkillIds);

        if (skillCodes is not null)
        {
            List<string> normalizedCodes = skillCodes
                .Select(static s => TaxonomyValidation.RequireValidCode(s, "ErrorAnalysis.Skill"))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            _skillCodes.AddRange(normalizedCodes);
        }
    }

    public string Code { get; private set; } = string.Empty;

    public string NameVi { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public string DescriptionVi { get; private set; } = string.Empty;

    public string DescriptionEn { get; private set; } = string.Empty;

    public int Severity { get; private set; }

    public int Version { get; private set; }

    public bool IsActive { get; private set; }

    public IReadOnlyCollection<Guid> SkillIds => _skillIds.AsReadOnly();

    public IReadOnlyCollection<string> SkillCodes => _skillCodes.AsReadOnly();

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    public static ErrorPattern Create(
        Guid id,
        string code,
        string nameVi,
        string nameEn,
        string descriptionVi,
        string descriptionEn,
        int severity,
        int version,
        IEnumerable<Skill> skills,
        bool isActive = true)
    {
        (List<Guid> skillIds, List<string> skillCodes) = ExtractSkills(skills);
        return new ErrorPattern(
            id,
            code,
            nameVi,
            nameEn,
            descriptionVi,
            descriptionEn,
            severity,
            version,
            skillIds,
            skillCodes,
            isActive);
    }

    private static (List<Guid> Ids, List<string> Codes) ExtractSkills(IEnumerable<Skill> skills)
    {
        ArgumentNullException.ThrowIfNull(skills);

        List<Skill> material = skills.ToList();
        if (material.Count == 0 || material.Any(static s => s is null))
        {
            throw new DomainException(
                "ErrorAnalysis.MissingLinkedSkill",
                "An error pattern must link to at least one non-null skill.");
        }

        return (
            material.Select(static s => s.Id).ToList(),
            material.Select(static s => s.Code).ToList());
    }
}
