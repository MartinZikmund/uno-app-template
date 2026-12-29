using System.Collections.ObjectModel;
using System.Collections.Specialized;
using AppTemplate.Core.Commands;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Commands;

[TestClass]
public class ListUpdateTests
{
    [TestMethod]
    [DataRow("", "about,settings", 0)]
    [DataRow("about,settings", "save,undo,about,settings", 2)]
    [DataRow("save,undo,about,settings", "about,settings", 2)]
    [DataRow("new,save,about,settings", "new,find,print,settings", 2)]
    [DataRow("about,settings", "", 0)]
    [DataRow("about,settings", "about,settings", 2)]
    public void UpdateTo_KeepsTheButtonsThatStay(string before, string after, int kept)
    {
        ObservableCollection<Button> buttons = [.. Split(before).Select(id => new Button(id))];
        List<Button> old = [.. buttons];

        buttons.UpdateTo(Split(after), (button, id) => button.Id == id, id => new Button(id));

        buttons.Select(button => button.Id).Should().Equal(Split(after));
        buttons.Intersect(old).Should().HaveCount(kept);
    }

    [TestMethod]
    public void UpdateTo_NeverTakesOutAButtonThatStays()
    {
        ObservableCollection<Button> buttons = [new("save"), new("about"), new("settings")];
        var settings = buttons[^1];
        List<object?> removed = [];
        buttons.CollectionChanged += (_, e) =>
        {
            e.Action.Should().BeOneOf(NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Remove);
            removed.AddRange(e.OldItems?.Cast<object>() ?? []);
        };

        buttons.UpdateTo(["new", "find", "settings"], (button, id) => button.Id == id, id => new Button(id));

        removed.Should().NotContain(settings, "it would lose the focus, even when it came back at once");
    }

    private static List<string> Split(string ids) => [.. ids.Split(',', StringSplitOptions.RemoveEmptyEntries)];

    private sealed class Button(string id)
    {
        public string Id => id;
    }
}
