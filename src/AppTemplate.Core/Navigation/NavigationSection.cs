namespace AppTemplate.Core.Navigation;

public enum NavigationSection
{
    //#if (explorerShell)
    Folders,
    //#endif
    //#if (mailShell)
    Notes,
    //#endif
    Main,
    Settings,
}
