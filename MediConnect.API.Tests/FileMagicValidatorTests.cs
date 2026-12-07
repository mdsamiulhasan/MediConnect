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
    }
}
