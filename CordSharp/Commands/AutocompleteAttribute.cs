namespace CordSharp.Core.Commands;

/// <summary>Marks an option whose suggestions are supplied by InteractionService.AutocompleteAsync.</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class AutocompleteAttribute : Attribute { }

public sealed record CommandChoice(string Name, object Value);
