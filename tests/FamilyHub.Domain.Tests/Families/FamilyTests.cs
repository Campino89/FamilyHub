using FamilyHub.Domain.Families;

namespace FamilyHub.Domain.Tests.Families;

public sealed class FamilyTests
{
    private readonly Guid _owner = Guid.NewGuid();

    [Fact]
    public void Constructor_CreatesFamilyWithExactlyOneOwner()
    {
        var family = new Family("  Familie Test  ", _owner);

        Assert.NotEqual(Guid.Empty, family.Id);
        Assert.Equal("Familie Test", family.Name);
        Assert.Equal(_owner, family.OwnerUserId);
        var member = Assert.Single(family.Members);
        Assert.Equal(family.Id, member.FamilyId);
        Assert.Equal(_owner, member.UserId);
        Assert.Equal(FamilyMemberRole.Owner, member.Role);
        Assert.True(family.ContainsMember(_owner));
        Assert.True(family.IsOwner(_owner));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Constructor_RejectsEmptyName(string? name) =>
        Assert.Throws<ArgumentException>(() => new Family(name!, _owner));

    [Fact]
    public void Constructor_RejectsTooLongName() =>
        Assert.Throws<ArgumentException>(() => new Family(new string('a', 101), _owner));

    [Fact]
    public void Constructor_RejectsEmptyOwnerId() =>
        Assert.Throws<ArgumentException>(() => new Family("Test", Guid.Empty));

    [Fact]
    public void Rename_NormalizesName()
    {
        var family = new Family("Test", _owner);
        family.Rename("  Neue Familie  ");
        Assert.Equal("Neue Familie", family.Name);
    }

    [Fact]
    public void Rename_InvalidName_PreservesExistingName()
    {
        var family = new Family("Test", _owner);
        Assert.Throws<ArgumentException>(() => family.Rename(" "));
        Assert.Equal("Test", family.Name);
    }

    [Fact]
    public void AddMember_CreatesRegularMember()
    {
        var family = new Family("Test", _owner);
        var user = Guid.NewGuid();
        Assert.True(family.AddMember(user));
        Assert.True(family.ContainsMember(user));
        Assert.False(family.IsOwner(user));
        var member = family.Members.Single(x => x.UserId == user);
        Assert.Equal(family.Id, member.FamilyId);
        Assert.Equal(FamilyMemberRole.Member, member.Role);
    }

    [Fact]
    public void AddMember_DuplicateIsIdempotent()
    {
        var family = new Family("Test", _owner);
        var user = Guid.NewGuid();
        Assert.True(family.AddMember(user));
        Assert.False(family.AddMember(user));
        Assert.False(family.AddMember(_owner));
        Assert.Equal(2, family.Members.Count);
        Assert.Equal(_owner, family.OwnerUserId);
    }

    [Fact]
    public void RemoveMember_RemovesRegularMemberAndKeepsOwner()
    {
        var family = new Family("Test", _owner);
        var user = Guid.NewGuid();
        family.AddMember(user);
        Assert.True(family.RemoveMember(user));
        Assert.False(family.ContainsMember(user));
        Assert.False(family.RemoveMember(user));
        Assert.Equal(_owner, Assert.Single(family.Members).UserId);
    }

    [Fact]
    public void RemoveMember_RejectsOwner()
    {
        var family = new Family("Test", _owner);
        Assert.Throws<InvalidOperationException>(() => family.RemoveMember(_owner));
        Assert.Equal(_owner, family.OwnerUserId);
        Assert.Single(family.Members);
    }

    [Fact]
    public void TransferOwnership_ReplacesOwnerAndKeepsFormerOwnerAsMember()
    {
        var family = new Family("Test", _owner);
        var user = Guid.NewGuid();
        family.AddMember(user);
        family.TransferOwnership(user);

        Assert.Equal(user, family.OwnerUserId);
        Assert.True(family.IsOwner(user));
        Assert.False(family.IsOwner(_owner));
        Assert.True(family.ContainsMember(_owner));
        Assert.Single(family.Members, x => x.Role == FamilyMemberRole.Owner);
        Assert.True(family.RemoveMember(_owner));
        Assert.Equal(user, family.OwnerUserId);
    }

    [Fact]
    public void TransferOwnership_ToNonMemberFailsWithoutChangingOwner()
    {
        var family = new Family("Test", _owner);
        Assert.Throws<InvalidOperationException>(() => family.TransferOwnership(Guid.NewGuid()));
        Assert.Equal(_owner, family.OwnerUserId);
    }

    [Fact]
    public void TransferOwnership_ToCurrentOwnerIsIdempotent()
    {
        var family = new Family("Test", _owner);
        family.TransferOwnership(_owner);
        Assert.Equal(_owner, family.OwnerUserId);
        Assert.Single(family.Members);
    }

    [Fact]
    public void MembershipChanges_RejectEmptyUserId()
    {
        var family = new Family("Test", _owner);
        Assert.Throws<ArgumentException>(() => family.AddMember(Guid.Empty));
        Assert.Throws<ArgumentException>(() => family.RemoveMember(Guid.Empty));
        Assert.Throws<ArgumentException>(() => family.TransferOwnership(Guid.Empty));
        Assert.Single(family.Members);
    }

    [Fact]
    public void SeparateFamilies_HaveSeparateMemberships()
    {
        var first = new Family("Test", _owner);
        var second = new Family("Test", Guid.NewGuid());
        var member = Guid.NewGuid();
        first.AddMember(member);

        Assert.NotEqual(first.Id, second.Id);
        Assert.True(first.ContainsMember(member));
        Assert.False(second.ContainsMember(member));
    }
}
