// =============================================================================
// CordSharp - A high-performance, zero-allocation .NET 8/9 Discord bot library
// =============================================================================
// File        : RequireBotPermissionAttribute.cs
// Namespace   : CordSharp.Core.Preconditions
// Description : Precondition that verifies the bot itself holds the required
//               Discord bitwise permission flags in the current channel/guild
//               context before allowing the command to proceed.
// Author      : CordSharp Contributors
// License     : MIT
// =============================================================================

using System;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace CordSharp.Core.Preconditions
{
    // =========================================================================
    // RequireBotPermissionAttribute
    // =========================================================================

    /// <summary>
    /// Precondition that asserts the bot holds all specified Discord permission
    /// flags in the current channel context before allowing the command to proceed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This attribute mirrors <see cref="RequireUserPermissionAttribute"/> but
    /// operates on <see cref="CommandContext.BotPermissions"/> rather than
    /// <see cref="CommandContext.UserPermissions"/>.  It is typically applied to
    /// commands that require the bot to take actions it may not be permitted to
    /// perform (e.g., deleting messages, moving members, managing channels).
    /// </para>
    /// <para>
    /// Adding this check as an early guard prevents cryptic "Missing Access" errors
    /// from being surfaced as unhandled exceptions from the Discord REST API.
    /// </para>
    /// <para>
    /// A bot with the <see cref="DiscordPermission.Administrator"/> flag automatically
    /// passes all permission checks, consistent with Discord's own authorisation model.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// // Ensure the bot can delete messages before running a purge command:
    /// [RequireBotPermission(DiscordPermission.ManageMessages)]
    /// public async Task PurgeAsync(int count) { ... }
    ///
    /// // Require multiple bot permissions (AND — bot must have ALL):
    /// [RequireBotPermission(DiscordPermission.MuteMembers | DiscordPermission.DeafenMembers)]
    /// public async Task SilenceAsync(ulong userId) { ... }
    ///
    /// // OR logic via grouping — bot needs EITHER ManageChannels OR Administrator:
    /// [RequireBotPermission(DiscordPermission.ManageChannels, Group = "BotPerm")]
    /// [RequireBotPermission(DiscordPermission.Administrator,  Group = "BotPerm")]
    /// public async Task LockChannelAsync() { ... }
    /// </code>
    /// </example>
    [AttributeUsage(
        AttributeTargets.Class | AttributeTargets.Method,
        AllowMultiple = true,
        Inherited = true)]
    public sealed class RequireBotPermissionAttribute : PreconditionAttribute
    {
        // -------------------------------------------------------------------------
        // Fields
        // -------------------------------------------------------------------------

        private readonly DiscordPermission _requiredPermissions;

        // -------------------------------------------------------------------------
        // Constructor
        // -------------------------------------------------------------------------

        /// <summary>
        /// Initialises a new <see cref="RequireBotPermissionAttribute"/> that
        /// requires the bot to hold the specified permission flags.
        /// </summary>
        /// <param name="permissions">
        /// One or more <see cref="DiscordPermission"/> values combined with the
        /// bitwise OR operator.  The bot must possess <b>all</b> specified flags
        /// (unless it holds <see cref="DiscordPermission.Administrator"/>).
        /// </param>
        public RequireBotPermissionAttribute(DiscordPermission permissions)
        {
            _requiredPermissions = permissions;
        }

        // -------------------------------------------------------------------------
        // PreconditionAttribute implementation
        // -------------------------------------------------------------------------

        /// <inheritdoc/>
        public override async Task<PreconditionResult> CheckPermissionsAsync(
            CommandContext context,
            IServiceProvider services,
            CommandMetadata command)
        {
            ulong effectivePerms = context.BotPermissions;
            if (context is CordSharp.Core.Commands.PreconditionContextAdapter adapter &&
                adapter.CoreContext.Interaction == null && context.GuildId.HasValue)
            {
                var client = adapter.CoreContext.Client;
                var bot = await client.GetCurrentBotUserAsync().ConfigureAwait(false);
                effectivePerms = await client.GetChannelMemberPermissionsAsync(context.ChannelId, bot?.Id ?? 0).ConfigureAwait(false);
            }

            // Administrator bypasses all permission checks.
            if (HasFlag(effectivePerms, (ulong)DiscordPermission.Administrator))
                return PreconditionResult.FromSuccess();

            ulong required = (ulong)_requiredPermissions;

            if ((effectivePerms & required) == required)
                return PreconditionResult.FromSuccess();

            string missingNames = BuildMissingPermissionNames(effectivePerms, required);

            return PreconditionResult.FromError(
                $"The bot is missing the following permission(s) required to execute this command: {missingNames}.",
                PreconditionErrorType.MissingBotPermission);
        }

        // -------------------------------------------------------------------------
        // Private helpers
        // -------------------------------------------------------------------------

        /// <summary>
        /// Determines whether a specific flag bit is set within a permission bitfield.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool HasFlag(ulong permissions, ulong flag)
            => (permissions & flag) == flag;

        /// <summary>
        /// Produces a comma-separated list of human-readable permission names that
        /// are present in <paramref name="required"/> but absent from
        /// <paramref name="effectivePerms"/>.
        /// </summary>
        private static string BuildMissingPermissionNames(ulong effectivePerms, ulong required)
        {
            ulong missing = required & ~effectivePerms;

            var sb = new StringBuilder();
            foreach (DiscordPermission perm in Enum.GetValues<DiscordPermission>())
            {
                ulong bit = (ulong)perm;
                if (bit != 0 && (missing & bit) == bit)
                {
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(perm.ToString());
                }
            }
            return sb.Length > 0 ? sb.ToString() : "Unknown";
        }
    }
}
