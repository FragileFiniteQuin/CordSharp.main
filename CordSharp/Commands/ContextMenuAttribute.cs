namespace CordSharp.Core.Commands;

public enum ContextMenuType { User = 2, Message = 3 }

[AttributeUsage(AttributeTargets.Method)]
public sealed class ContextMenuAttribute : Attribute
{
    public string Name { get; }
    public ContextMenuType Type { get; }

    public ContextMenuAttribute(string name, ContextMenuType type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Length > 32) throw new ArgumentOutOfRangeException(nameof(name));
        if (!Enum.IsDefined(type)) throw new ArgumentOutOfRangeException(nameof(type));
        Name = name;
        Type = type;
    }
}
