using System.Reflection;
using Microsoft.UI.Xaml.Controls;

namespace AppTemplate.Core.Navigation;

/// <summary>
/// Finds out which section pages belong to, from their <see cref="NavigationInfoAttribute"/>.
/// </summary>
public static class PageSections
{
    /// <summary>The section of the last page. A page without one belongs to the page before it.</summary>
    /// <param name="pages">The way back and the open page, oldest first.</param>
    public static NavigationSection? Find(IEnumerable<Type> pages) =>
        pages.Select(GetInfo).LastOrDefault(info => info is not null)?.Section;

    public static NavigationInfoAttribute? GetInfo(Type page)
    {
        // The attribute may be on a base class, such as an intermediate ViewBase<T>.
        for (var type = page; type is not null && type != typeof(Page); type = type.BaseType)
        {
            if (type.GetCustomAttribute<NavigationInfoAttribute>() is { } info)
            {
                return info;
            }
        }

        return null;
    }
}
