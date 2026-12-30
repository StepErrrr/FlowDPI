namespace Flow;

static class Audit
{
    // Do not log paths, URLs, exception text, process output or local identifiers.
    internal static string Code(Exception e) => e switch
    {
        EngineException x when Enum.IsDefined(x.Kind) => "engine." + x.Kind,
        OperationCanceledException => "cancelled",
        UnauthorizedAccessException => "denied",
        IOException => "io",
        _ => "unexpected"
    };
    public static bool ValidRelease(string url, string? digest)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.Host != "github.com" || !uri.IsDefaultPort || uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "") return false;
        return System.Text.RegularExpressions.Regex.IsMatch(uri.AbsolutePath,
            @"^/StepErrrr/FlowDPI/releases/download/v?[0-9]+\.[0-9]+\.[0-9]+/FlowDPI-[0-9]+\.[0-9]+\.[0-9]+-x64\.exe\z") &&
            digest != null && System.Text.RegularExpressions.Regex.IsMatch(digest, @"^sha256:[a-f0-9]{64}\z");
    }
}
