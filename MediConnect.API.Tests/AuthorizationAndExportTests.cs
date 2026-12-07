using MediConnect.API.Services.Doctor;
using MediConnect.API.Services.Notifications;
using MediConnect.API.Services.Reports;
using System.Security.Claims;
using Xunit;
namespace MediConnect.API.Tests;
public sealed class AuthorizationAndExportTests
{
    [Theory]
    [InlineData(false,false,false)]
    [InlineData(false,true,false)]
    [InlineData(true,false,false)]
    [InlineData(true,true,true)]
    public void DoctorMustBeActiveAndExplicitlyPublic(bool active,bool isPublic,bool expected)
        => Assert.Equal(expected,PublicDoctorVisibilityPolicy.CanPublish(active,isPublic));

    [Theory]
    [InlineData("/images/doctor.png", "/images/doctor.png")]
    [InlineData("C:\\private\\doctor.jpg", null)]
    [InlineData("//external.example/image.png", null)]
    [InlineData("/images/%2e%2e/private.png", null)]
    [InlineData("https://tracker.example/pixel.png", null)]
    [InlineData("javascript:alert(1)", null)]
    public void PublicImageReferenceDoesNotExposePathsOrExternalUrls(string input,string? expected)
        => Assert.Equal(expected,PublicDoctorVisibilityPolicy.SafeImageReference(input));

    [Fact]
    public void CsvEscapesQuotesAndPreservesCommasAndNewlines()
        => Assert.Equal("\"a,\"\"b\r\nc\"",CsvEscaper.Escape("a,\"b\r\nc"));

    [Theory]
    [InlineData("=1+1","\"'=1+1\"")]
    [InlineData("  @SUM(A1:A2)","\"'  @SUM(A1:A2)\"")]
    public void CsvNeutralizesFormulaLeadingValues(string input,string expected)
        => Assert.Equal(expected,CsvEscaper.Escape(input));

    [Fact]
    public void EventKeysAreStableButRecipientScoped()
    {
        var first=NotificationEventKey.For("appointment-status",42,7,"Confirmed");
        Assert.Equal(first,NotificationEventKey.For("appointment-status",42,7,"Confirmed"));
        Assert.NotEqual(first,NotificationEventKey.For("appointment-status",42,8,"Confirmed"));
        Assert.NotEqual(first,NotificationEventKey.For("appointment-status",42,7,"Cancelled"));
    }

    [Fact]
    public void NotificationIdentityUsesOnlyAuthenticatedPositiveNameIdentifier()
    {
        var anonymous=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,"12")}));
        Assert.False(NotificationCallerIdentity.TryGetUserId(anonymous,out _));
        var authenticated=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,"12")},"jwt"));
        Assert.True(NotificationCallerIdentity.TryGetUserId(authenticated,out var id)); Assert.Equal(12,id);
        var invalid=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,"-1")},"jwt"));
        Assert.False(NotificationCallerIdentity.TryGetUserId(invalid,out _));
    }
}
