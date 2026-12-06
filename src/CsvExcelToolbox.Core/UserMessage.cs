namespace CsvExcelToolbox.Core;

/// <summary>
/// A message for the user: the key of a text in the application's translations and the values to put into it. The
/// core library never contains user interface texts, so the same message can be shown in Finnish or English.
/// </summary>
public sealed record UserMessage(string Key, params object[] Args)
{
    public override string ToString() => Args.Length == 0 ? Key : $"{Key}: {string.Join(", ", Args)}";
}

/// <summary>A problem the user can fix, such as a malformed file or a missing column.</summary>
public sealed class ToolboxException : Exception
{
    public ToolboxException(string key, params object[] args)
        : this(new UserMessage(key, args))
    {
    }

    public ToolboxException(UserMessage message, Exception? inner = null)
        : base(message.ToString(), inner)
    {
        UserMessage = message;
    }

    public ToolboxException()
        : this("error")
    {
    }

    public ToolboxException(string message)
        : this(message, [])
    {
    }

    public ToolboxException(string message, Exception inner)
        : this(new UserMessage(message), inner)
    {
    }

    public UserMessage UserMessage { get; }
}
