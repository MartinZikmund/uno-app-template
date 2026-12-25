namespace AppTemplate.Core.Services;

public enum ShareResult
{
    /// <summary>The share sheet opened. Whether the user then shared anything isn't known.</summary>
    Opened,

    /// <summary>It was copied to the clipboard instead. Nothing on the screen shows that, so tell the user.</summary>
    Copied,

    /// <summary>It was neither shared nor copied. Tell the user.</summary>
    Failed,
}
