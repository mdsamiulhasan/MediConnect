namespace MediConnect.API.Services.Doctor;
public static class PublicDoctorVisibilityPolicy
{
    public static bool CanPublish(bool isActive,bool isPublic)=>isActive&&isPublic;
    public static string? SafeImageReference(string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return null;
        var candidate=value.Trim();
        if(candidate.Contains('\r')||candidate.Contains('\n'))return null;
        if(candidate.StartsWith('/'))
        {
            if(candidate.StartsWith("//",StringComparison.Ordinal)||candidate.Contains('\\'))return null;
            string decoded;
            try{decoded=Uri.UnescapeDataString(candidate);}catch{return null;}
            if(decoded.Contains('\\')||decoded.Split('/').Any(part=>part==".."))return null;
            return candidate;
        }
        return null;
    }
}
