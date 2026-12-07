// =============================================================================
//  SlashCommandAttribute.cs — Application Command Metadata Router
//  Target Runtime  : .NET 8 / .NET 9
//  Namespace       : CordSharp.Core.Commands
//  Version         : 1.0.0 (Enterprise Meta-Schema Update)
// =============================================================================

using System;

namespace CordSharp.Core.Commands
{
    /// <summary>
    /// Explicit structural attribute used to register, build schemas, and route 
    /// Discord Slash Commands (Type 2 Interactions) compliant with API v10.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class SlashCommandAttribute : Attribute
    {
        /// <summary>Gets the unique, lowercase trigger name of the application command.</summary>
        public string Name { get; }

        /// <summary>Gets the human-readable description displayed in the Discord UI client.</summary>
        public string Description { get; }

        /// <summary>Gets or sets whether the command is age-restricted (NSFW).</summary>
        public bool IsNsfw { get; set; }

        /// <summary>Gets or sets whether the command can be executed within direct messages (DMs).</summary>
        public bool AllowInDms { get; set; } = true;

        /// <summary>
        /// Gets or sets the default bitfield permission string required by guild members to invoke this command.
        /// (e.g., "8" for Administrator, "4" for Ban Members).
        /// </summary>
        public string? DefaultMemberPermissions { get; set; }

        /// <summary>
        /// Gets or sets the parent group name if this command serves as a Sub-Command.
        /// (e.g., if set to "mod", this creates "/mod [command_name]").
        /// </summary>
        public string? GroupName { get; set; }

        /// <summary>
        /// Initialises a new strongly-typed Application Command metadata router block.
        /// </summary>
        /// <param name="name">The trigger name. Must comply with Discord's regex constraints ^[-_\w\p{L}\p{N}]{1,32}$</param>
        /// <param name="description">The display description (1–100 characters).</param>
        public SlashCommandAttribute(string name, string description)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Application command integration boundary requires a non-empty name.", nameof(name));

            if (string.IsNullOrWhiteSpace(description))
                throw new ArgumentException("Application command integration boundary requires a non-empty description.", nameof(description));

            if (description.Length > 100)
                throw new ArgumentException("Discord UI boundaries restrict slash command descriptions to a maximum of 100 characters.", nameof(description));

            // Discord API v10 regex kuralı: Sadece küçük harf, sayfa, alt çizgi ve tire kabul edilir.
            Name = name.ToLowerInvariant().Trim();
            if (Name.Length is < 1 or > 32 || Name.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_')))
                throw new ArgumentException("Command names require 1–32 letters, digits, hyphens or underscores.", nameof(name));
            Description = description.Trim();
        }

        /// <summary>
        /// Dynamically compiles this attribute's metadata into a payload object 
        /// that complies directly with the Discord POST /applications/{id}/commands JSON schema.
        /// </summary>
        public object ToDiscordSchemaPayload()
        {
            return new
            {
                name = Name,
                description = Description,
                type = 1, // CHAT_INPUT (Slash Command)
                nsfw = IsNsfw,
                dm_permission = AllowInDms,
                default_member_permissions = DefaultMemberPermissions
            };
        }
    }
}
