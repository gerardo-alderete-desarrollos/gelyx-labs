using GelyxLabs.Application.Features.Meetings;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class MeetingAccessTests
{
    private static readonly Guid AdvisorId = Guid.NewGuid();
    private static readonly Guid OtherAdvisorId = Guid.NewGuid();

    [Fact]
    public void CanReadAll_RequiresThePermission()
    {
        Assert.True(MeetingAccess.CanReadAll(["meetings.read", "meetings.read-all"]));
        Assert.False(MeetingAccess.CanReadAll(["meetings.read"]));
    }

    [Fact]
    public void ScopeAdvisorId_IsNullWhenTheUserCanReadAll()
    {
        Assert.Equal(AdvisorId, MeetingAccess.ScopeAdvisorId(AdvisorId, canReadAll: false));
        Assert.Null(MeetingAccess.ScopeAdvisorId(AdvisorId, canReadAll: true));
        Assert.Null(MeetingAccess.ScopeAdvisorId(null, canReadAll: false));
    }

    [Fact]
    public void CanAccess_AllowsOwnMeetingsAndEverythingWhenUnscoped()
    {
        Assert.True(MeetingAccess.CanAccess(AdvisorId, AdvisorId, canReadAll: false));
        Assert.False(MeetingAccess.CanAccess(OtherAdvisorId, AdvisorId, canReadAll: false));
        Assert.True(MeetingAccess.CanAccess(OtherAdvisorId, AdvisorId, canReadAll: true));
        Assert.True(MeetingAccess.CanAccess(OtherAdvisorId, null, canReadAll: false));
    }
}
