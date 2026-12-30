namespace AppTemplate.Core.Navigation;

public enum NavigationSection
{
    //#if (explorerShell)
    Folders,
    //#endif
    //#if (mailShell)
    Notes,
    //#endif
    //#if (tilesShell)
    Start,
    //#endif
    Main,
    Settings,
}
