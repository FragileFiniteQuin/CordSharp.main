// =============================================================================
// CordSharp - A high-performance, zero-allocation .NET 8/9 Discord bot library
// =============================================================================
// File        : PreconditionAttribute.cs
// Namespace   : CordSharp.Core.Preconditions
// Description : Abstract base attribute for all command-level and module-level
//               preconditions. Supports Dependency Injection via IServiceProvider
//               and logical OR/AND grouping through the Group property.
// Author      : CordSharp Contributors
// License     : MIT
// =============================================================================

using System;
using System.Threading.Tasks;

namespace CordSharp.Core.Preconditions
{
    // =========================================================================
    // Supporting types expected from the broader CordSharp.Core namespace.
    // These stubs document the contracts this file depends upon; replace with
    // the real implementations from CordSharp.Core.Commands as they exist.
    // =========================================================================

    /// <summary>
    /// Provides contextual information about the command invocation, including
    /// the originating message, guild, channel, and the resolved invoking user.
    /// </summary>
    /// <remarks>
    /// This is a forward declaration stub. The authoritative definition lives in
    /// <c>CordSharp.Core.Commands.CommandContext</c>.
    /// </remarks>
    public abstract class CommandContext
    {
        /// <summary>Gets the snowflake ID of the guild in which the command was invoked, or <see langword="null"/> for DM contexts.</summary>
        public abstract ulong? GuildId { get; }

        /// <summary>Gets the snowflake ID of the channel in which the command was invoked.</summary>
        public abstract ulong ChannelId { get; }

        /// <summary>Gets the snowflake ID of the user who invoked the command.</summary>
        public abstract ulong UserId { get; }

        /// <summary>
        /// Gets the resolved bitwise permission flags for the invoking user in the
        /// current channel context (guild overrides applied).
        /// </summary>
        public abstract ulong UserPermissions { get; }

        /// <summary>
        /// Gets the resolved bitwise permission flags for the bot in the current
        /// channel context (guild overrides applied).
        /// </summary>
        public abstract ulong BotPermissions { get; }
    }

    /// <summary>
    /// Carries reflective metadata about the command being invoked: its declaring
    /// module type, method name, and parameter descriptors.
    /// </summary>
    /// <remarks>
    /// This is a forward declaration stub. The authoritative definition lives in
    /// <c>CordSharp.Core.Commands.CommandMetadata</c>.
    /// </remarks>
    public abstract class CommandMetadata
    {
        /// <summary>Gets the <see cref="Type"/> of the module class that declares this command.</summary>
        public abstract Type ModuleType { get; }

        /// <summary>Gets the name of the method that implements this command.</summary>
        public abstract string CommandName { get; }
    }

    // =========================================================================
    // PreconditionAttribute
    // =========================================================================

    /// <summary>
    /// Abstract base attribute applied to command modules or individual command
    /// methods to gate execution behind an arbitrary asynchronous check.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Subclass this attribute and override <see cref="CheckPermissionsAsync"/> to
    /// implement any custom precondition logic. The method receives a fully resolved
    /// <see cref="IServiceProvider"/> so that database connections, configuration
    /// snapshots, or any other DI-registered service can be consumed without
    /// coupling the attribute to a static service locator.
    /// </para>
    /// <para>
    /// <b>Logical Grouping:</b> Assign the same <see cref="Group"/> name to two or
    /// more attributes on the same target to apply OR logic between them — the group
    /// succeeds as soon as any one member passes.  Attributes with different (or no)
    /// group names are evaluated with AND logic by
    /// <see cref="PreconditionPipelineExecutor"/>.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// // Requires the user to have EITHER Manage Messages OR Administrator:
    /// [RequireUserPermission(DiscordPermission.ManageMessages, Group = "Perm")]
    /// [RequireUserPermission(DiscordPermission.Administrator,  Group = "Perm")]
    /// public async Task DeleteAsync() { ... }
    /// </code>
    /// </example>
    [AttributeUsage(
        AttributeTargets.Class | AttributeTargets.Method,
        AllowMultiple = true,
        Inherited = true)]
    public abstract class PreconditionAttribute : Attribute
    {
        // -------------------------------------------------------------------------
        // Properties
        // -------------------------------------------------------------------------

        /// <summary>
        /// Gets or sets an optional group identifier used to control logical
        /// evaluation semantics within <see cref="PreconditionPipelineExecutor"/>.
        /// </summary>
        /// <value>
        /// When two or more preconditions on the same target share the same
        /// non-<see langword="null"/> group name, the pipeline evaluates them with
        /// <b>OR</b> logic (the group passes if at least one member passes).
        /// Preconditions with <see langword="null"/> or distinct group names are
        /// evaluated with <b>AND</b> logic relative to every other group.
        /// </value>
        public string? Group { get; set; }

        // -------------------------------------------------------------------------
        // Abstract Method
        // -------------------------------------------------------------------------

        /// <summary>
        /// Asynchronously determines whether the precondition is satisfied for the
        /// current command invocation.
        /// </summary>
        /// <param name="context">
        /// The <see cref="CommandContext"/> representing the current invocation,
        /// including resolved permissions for the invoking user and the bot.
        /// </param>
        /// <param name="services">
        /// The <see cref="IServiceProvider"/> scoped to this request. Use
        /// <c>services.GetRequiredService&lt;T&gt;()</c> (or the non-throwing
        /// <c>GetService&lt;T&gt;()</c> variant) to resolve injected dependencies
        /// such as repositories, configuration, or feature-flag providers.
        /// </param>
        /// <param name="command">
        /// Metadata describing the command being checked, including its declaring
        /// module type and method name.  Useful when a single precondition type
        /// needs to behave differently based on which command it decorates.
        /// </param>
        /// <returns>
        /// A <see cref="Task{TResult}"/> that resolves to a
        /// <see cref="PreconditionResult"/> indicating success or structured failure.
        /// </returns>
        public abstract Task<PreconditionResult> CheckPermissionsAsync(
            CommandContext context,
            IServiceProvider services,
            CommandMetadata command);
    }
}