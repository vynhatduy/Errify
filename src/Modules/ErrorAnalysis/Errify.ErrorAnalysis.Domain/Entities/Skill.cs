using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.ErrorAnalysis.Domain.Entities;

public sealed class Skill : Entity
{
    private Skill()
    {
    }

    public Skill(
        Guid id,
        string code,
        string nameVi,
        string nameEn,
        string category,
        bool isActive = true)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("ErrorAnalysis.InvalidSkillId", "Skill Id cannot be empty.");
        }

        Code = TaxonomyValidation.RequireValidCode(code, "ErrorAnalysis.Skill");
        NameVi = TaxonomyValidation.RequireNonEmptyText(nameVi, nameof(nameVi));
        NameEn = TaxonomyValidation.RequireNonEmptyText(nameEn, nameof(nameEn));
        Category = TaxonomyValidation.RequireNonEmptyText(category, nameof(category));
        IsActive = isActive;
    }

    public string Code { get; private set; } = string.Empty;

    public string NameVi { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public string Category { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
