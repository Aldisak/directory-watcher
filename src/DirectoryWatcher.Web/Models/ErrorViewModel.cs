namespace DirectoryWatcher.Web.Models;

public sealed record ErrorViewModel
{
    /// <summary>
    /// Request identifier
    /// </summary>
    public string? RequestId { get; init; }

    /// <summary>
    /// True when <see cref="RequestId"/> is present and should be rendered in the error view.
    /// </summary>
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
