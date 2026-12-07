using System.Reflection;
using System.Text.Json;
using CordSharp.Core.Models;

namespace CordSharp.Core.Commands;

[AttributeUsage(AttributeTargets.Parameter)]
public sealed class OptionDescriptionAttribute(string description) : Attribute
{
    public string Description { get; } = description;
}

internal static class SlashParameters
{
    internal static int OptionType(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type.IsEnum || type == typeof(string)) return 3;
        if (type == typeof(int) || type == typeof(long)) return 4;
        if (type == typeof(bool)) return 5;
        if (type == typeof(DiscordUser) || type == typeof(DiscordGuildMember)) return 6;
        if (type == typeof(DiscordChannel)) return 7;
        if (type == typeof(DiscordRole)) return 8;
        if (type == typeof(double)) return 10;
        if (type == typeof(DiscordAttachment)) return 11;
        throw new NotSupportedException($"Unsupported slash command option type: {type.Name}");
    }

    internal static object[] Schema(ParameterInfo[] parameters) => parameters
        .OrderBy(parameter => parameter.IsOptional)
        .Select(parameter => new
        {
            name = parameter.Name!.ToLowerInvariant(),
            description = parameter.GetCustomAttribute<OptionDescriptionAttribute>()?.Description ?? parameter.Name!,
            type = OptionType(parameter.ParameterType),
            required = !parameter.IsOptional,
            choices = Choices(parameter),
            autocomplete = parameter.IsDefined(typeof(AutocompleteAttribute)) ? (bool?)true : null
        }).ToArray();

    private static CommandChoice[]? Choices(ParameterInfo parameter)
    {
        var type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        if (parameter.IsDefined(typeof(AutocompleteAttribute)) && (type.IsEnum || OptionType(type) is not (3 or 4 or 10)))
            throw new InvalidOperationException($"Option {parameter.Name} cannot use autocomplete.");
        if (!type.IsEnum) return null;
        var names = Enum.GetNames(type);
        if (names.Length > 25) throw new InvalidOperationException($"Enum {type.Name} exceeds Discord's 25 choices.");
        return names.Select(name => new CommandChoice(name, name)).ToArray();
    }

    internal static object?[] Bind(ParameterInfo[] parameters, InteractionData data, List<InteractionOption>? options)
    {
        if (parameters.Length == 0) return Array.Empty<object?>();
        return parameters.Select(parameter =>
        {
            var option = options?.Find(item => string.Equals(item.Name, parameter.Name, StringComparison.OrdinalIgnoreCase));
            if (option == null)
            {
                if (parameter.IsOptional) return parameter.DefaultValue;
                throw new ArgumentException($"Missing required option '{parameter.Name}'.");
            }
            var value = option.Value;
            var type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
            if (type.IsEnum) return Enum.Parse(type, value.GetString()!, ignoreCase: false);
            string? collection = OptionType(type) switch
            {
                6 => type == typeof(DiscordUser) ? "users" : "members",
                7 => "channels", 8 => "roles", 11 => "attachments", _ => null
            };
            if (collection == null) return value.Deserialize(type);
            string id = value.GetString()!;
            var entity = data.Resolved.GetProperty(collection).GetProperty(id).Deserialize(type);
            if (entity is DiscordGuildMember member)
                member.User = data.Resolved.GetProperty("users").GetProperty(id).Deserialize<DiscordUser>();
            return entity;
        }).ToArray();
    }
}
