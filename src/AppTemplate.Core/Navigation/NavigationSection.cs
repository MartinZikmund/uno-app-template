namespace AppTemplate.Core.Navigation;

public enum NavigationSection
{
    //#if (explorerShell)
    Folders,
    //#endif
    //#if (tilesShell)
    Start,
    //#endif
    Main,
    Settings,
}
