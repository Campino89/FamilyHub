using FamilyHub.Domain.Families;
namespace FamilyHub.Domain.Meals;

public class SideDish : IFamilyOwned
{
    public Guid Id { get; private set; }

    public Guid? FamilyId { get; private set; }

    public void AssignFamily(Guid familyId) => FamilyId = FamilyOwnership.Assign(FamilyId, familyId);

    public string Name { get; private set; } = string.Empty;

    private SideDish()
    {
    }

    public SideDish(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException(
                "Der Name der Beilage darf nicht leer sein.",
                nameof(name));
        }

        Id = Guid.NewGuid();
        Name = name.Trim();
    }
}
