namespace MediConnect.API.Services.Content;

public sealed class ContentAccessNotFoundException : Exception
{
    public ContentAccessNotFoundException() : base("Content access resource not found.") { }
}

public sealed class ContentAuthenticationRequiredException : Exception
{
    public ContentAuthenticationRequiredException() : base("Authentication is required to view this content.") { }
}
