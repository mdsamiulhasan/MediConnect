using MediConnect.API.Services.Content;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MediConnect.API.Tests;

public sealed class FileMagicValidatorTests
{
    private readonly FileMagicValidator _validator = new(NullLogger<FileMagicValidator>.Instance);

    [Fact]
    public void RejectsJpegBytesClaimedAsPng()
    {
        using var stream = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0 });
        Assert.Null(_validator.Validate(stream, ".png", "image/png"));
    }

    [Fact]
    public void AcceptsJpegBytesWithMatchingType()
    {
        using var stream = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0 });
        Assert.Equal("image/jpeg", _validator.Validate(stream, ".jpg", "image/jpeg"));
        Assert.Equal(0,stream.Position);
    }

    [Fact]
    public void RejectsGenericEbmlThatDoesNotDeclareWebm()
    {
        using var stream=new MemoryStream(new byte[]{0x1A,0x45,0xDF,0xA3,0x84,0x42,0x86,0x81,0x01});
        Assert.Null(_validator.Validate(stream,".webm","video/webm"));
    }

    [Fact]
    public void AcceptsEbmlWithWebmDocTypeAndVersion()
    {
        using var stream=new MemoryStream(new byte[]{0x1A,0x45,0xDF,0xA3,0x8B,0x42,0x86,0x81,0x01,0x42,0x82,0x84,0x77,0x65,0x62,0x6D});
        Assert.Equal("video/webm",_validator.Validate(stream,".webm","video/webm"));
    }

    [Fact]
    public void RejectsUnknownBytesForPdf()
    {
        using var stream=new MemoryStream(new byte[]{0x00,0x01,0x02,0x03});
        Assert.Null(_validator.Validate(stream,".pdf","application/pdf"));
    }
}
