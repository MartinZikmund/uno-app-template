namespace AppTemplate.Core.Commands;

/// <summary>
/// The window the commands are in. The shell implements it.
/// </summary>
public interface IClosableWindow
{
    void Close();
}
