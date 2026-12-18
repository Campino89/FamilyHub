using FamilyHub.Domain.Families;

namespace FamilyHub.Domain.Tests.Families;

public sealed class FamilyInvitationTests
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static FamilyInvitation Create() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "PERSON@EXAMPLE.TEST", new string('A', 64), Created);

    [Fact]
    public void InvitationExpiresAfter48Hours()
    {
        var invite = Create();
        Assert.True(invite.CanAccept("PERSON@EXAMPLE.TEST", Created.AddHours(47)));
        Assert.False(invite.CanAccept("PERSON@EXAMPLE.TEST", Created.AddHours(48)));
    }

    [Fact]
    public void WrongEmailDoesNotConsumeInvitation()
    {
        var invite = Create();
        Assert.False(invite.TryAccept("OTHER@EXAMPLE.TEST", Created.AddHours(1)));
        Assert.Null(invite.AcceptedUtc);
    }

    [Fact]
    public void InvitationCanBeConsumedOnlyOnce()
    {
        var invite = Create();
        Assert.True(invite.TryAccept("PERSON@EXAMPLE.TEST", Created.AddHours(1)));
        Assert.False(invite.TryAccept("PERSON@EXAMPLE.TEST", Created.AddHours(2)));
        Assert.Equal(Created.AddHours(1), invite.AcceptedUtc);
    }
}
