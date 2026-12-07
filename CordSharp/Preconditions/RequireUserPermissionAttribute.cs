// =============================================================================
// CordSharp - A high-performance, zero-allocation .NET 8/9 Discord bot library
// =============================================================================
// File        : RequireUserPermissionAttribute.cs
// Namespace   : CordSharp.Core.Preconditions
// Description : Precondition that gates command execution behind one or more
//               Discord bitwise permission flags resolved for the invoking user
//               in the current channel/guild context.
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
    // DiscordPermission flags enum
    // =========================================================================

    /// <summary>
    /// Strongly-typed enumeration of Discord permission bit flags as defined by
    /// the Discord API (https://discord.com/developers/docs/topics/permissions).
    /// </summary>
    /// <remarks>
    /// This enum uses <see cref="FlagsAttribute"/> so that multiple permissions
    /// can be combined with the bitwise OR operator:
    /// <code>
    /// var required = DiscordPermission.ManageMessages | DiscordPermission.KickMembers;
    /// </code>
    /// Values are stored as <see cref="ulong"/> to cover the full 53-bit range
    /// Discord currently uses (JavaScript's safe-integer boundary).
    /// </remarks>
    [Flags]
    public enum DiscordPermission : ulong
    {
        /// <summary>No permissions.</summary>
        None = 0,

        /// <summary>Allows creation of instant invites.</summary>
        CreateInstantInvite = 0x0000000000000001UL,

        /// <summary>Allows kicking members.</summary>
        KickMembers = 0x0000000000000002UL,

        /// <summary>Allows banning members.</summary>
        BanMembers = 0x0000000000000004UL,

        /// <summary>Allows all permissions and bypasses channel permission overwrites.</summary>
        Administrator = 0x0000000000000008UL,

        /// <summary>Allows management and editing of channels.</summary>
        ManageChannels = 0x0000000000000010UL,

        /// <summary>Allows management and editing of the guild.</summary>
        ManageGuild = 0x0000000000000020UL,

        /// <summary>Allows for the addition of reactions to messages.</summary>
        AddReactions = 0x0000000000000040UL,

        /// <summary>Allows for viewing of audit logs.</summary>
        ViewAuditLog = 0x0000000000000080UL,

        /// <summary>Allows guild members to view a channel, which includes reading messages in text channels and joining voice channels.</summary>
        ViewChannel = 0x0000000000000400UL,

        /// <summary>Allows for sending messages in a channel and creating threads in a forum.</summary>
        SendMessages = 0x0000000000000800UL,

        /// <summary>Allows for sending of text-to-speech messages.</summary>
        SendTTSMessages = 0x0000000000001000UL,

        /// <summary>Allows for deletion of other users' messages.</summary>
        ManageMessages = 0x0000000000002000UL,

        /// <summary>Links sent by users with this permission will be auto-embedded.</summary>
        EmbedLinks = 0x0000000000004000UL,

        /// <summary>Allows for uploading images and files.</summary>
        AttachFiles = 0x0000000000008000UL,

        /// <summary>Allows for reading of message history.</summary>
        ReadMessageHistory = 0x0000000000010000UL,

        /// <summary>Allows for using the @everyone tag to notify all users in a channel.</summary>
        MentionEveryone = 0x0000000000020000UL,

        /// <summary>Allows the usage of custom emojis from other servers.</summary>
        UseExternalEmojis = 0x0000000000040000UL,

        /// <summary>Allows for viewing guild insights.</summary>
        ViewGuildInsights = 0x0000000000080000UL,

        /// <summary>Allows for joining of a voice channel.</summary>
        Connect = 0x0000000000100000UL,

        /// <summary>Allows for speaking in a voice channel.</summary>
        Speak = 0x0000000000200000UL,

        /// <summary>Allows for muting members in a voice channel.</summary>
        MuteMembers = 0x0000000000400000UL,

        /// <summary>Allows for deafening of members in a voice channel.</summary>
        DeafenMembers = 0x0000000000800000UL,

        /// <summary>Allows for moving of members between voice channels.</summary>
        MoveMembers = 0x0000000001000000UL,

        /// <summary>Allows for using voice-activity-detection in a voice channel.</summary>
        UseVAD = 0x0000000002000000UL,

        /// <summary>Allows for modification of own nickname.</summary>
        ChangeNickname = 0x0000000004000000UL,

        /// <summary>Allows for modification of other users' nicknames.</summary>
        ManageNicknames = 0x0000000008000000UL,

        /// <summary>Allows management and editing of roles.</summary>
        ManageRoles = 0x0000000010000000UL,

        /// <summary>Allows management and editing of webhooks.</summary>
        ManageWebhooks = 0x0000000020000000UL,

        /// <summary>Allows management and editing of emojis and stickers.</summary>
        ManageEmojisAndStickers = 0x0000000040000000UL,

        /// <summary>Allows members to use application commands.</summary>
        UseApplicationCommands = 0x0000000080000000UL,

        /// <summary>Allows for requesting to speak in stage channels.</summary>
        RequestToSpeak = 0x0000000100000000UL,

        /// <summary>Allows for creating, editing, and deleting scheduled events.</summary>
        ManageEvents = 0x0000000200000000UL,

        /// <summary>Allows for deleting and archiving threads, and viewing all private threads.</summary>
        ManageThreads = 0x0000000400000000UL,

        /// <summary>Allows for creating public and announcement threads.</summary>
        CreatePublicThreads = 0x0000000800000000UL,

        /// <summary>Allows for creating private threads.</summary>
        CreatePrivateThreads = 0x0000001000000000UL,

        /// <summary>Allows the usage of custom stickers from other servers.</summary>
        UseExternalStickers = 0x0000002000000000UL,

        /// <summary>Allows for sending messages in threads.</summary>
        SendMessagesInThreads = 0x0000004000000000UL,

        /// <summary>Allows for using Activities (applications with the EMBEDDED flag) in a voice channel.</summary>
        UseEmbeddedActivities = 0x0000008000000000UL,

        /// <summary>Allows for timing out users to prevent them from sending or reacting to messages in chat and threads.</summary>
        ModerateMembers = 0x0000010000000000UL,
        ViewCreatorMonetizationAnalytics = 1UL << 41,
        UseSoundboard = 1UL << 42,
        CreateGuildExpressions = 1UL << 43,
        CreateEvents = 1UL << 44,
        UseExternalSounds = 1UL << 45,
        SendVoiceMessages = 1UL << 46,

        SetVoiceChannelStatus = 1UL << 48,
        SendPolls = 1UL << 49,
        UseExternalApps = 1UL << 50,
        PinMessages = 1UL << 51,
        BypassSlowmode = 1UL << 52,
    }

    // =========================================================================
    // RequireUserPermissionAttribute
    // =========================================================================

    /// <summary>
    /// Precondition that asserts the invoking user holds all specified
    /// Discord permission flags in the current channel context before allowing
    /// the command to proceed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The permission check is performed against <see cref="CommandContext.UserPermissions"/>,
    /// which is expected to be the fully-resolved effective permission bitfield
    /// (guild base permissions combined with channel-level permission overwrites)
    /// provided by the <see cref="CommandContext"/> implementation.
    /// </para>
    /// <para>
    /// Users with the <see cref="DiscordPermission.Administrator"/> flag
    /// automatically pass all permission checks, matching Discord's own behaviour.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// // Require a single permission:
    /// [RequireUserPermission(DiscordPermission.ManageMessages)]
    /// public async Task PurgeAsync(int count) { ... }
    ///
    /// // Require multiple permissions (AND logic — user must have ALL):
    /// [RequireUserPermission(DiscordPermission.KickMembers | DiscordPermission.BanMembers)]
    /// public async Task StrictModAsync() { ... }
    ///
    /// // OR logic via grouping (user must have EITHER):
    /// [RequireUserPermission(DiscordPermission.ManageMessages, Group = "Mod")]
    /// [RequireUserPermission(DiscordPermission.Administrator,  Group = "Mod")]
    /// public async Task FlexibleModAsync() { ... }
    /// </code>
    /// </example>
    [AttributeUsage(
        AttributeTargets.Class | AttributeTargets.Method,
        AllowMultiple = true,
        Inherited = true)]
    public sealed class RequireUserPermissionAttribute : PreconditionAttribute
    {
        // -------------------------------------------------------------------------
        // Fields
        // -------------------------------------------------------------------------

        private readonly DiscordPermission _requiredPermissions;

        // -------------------------------------------------------------------------
        // Constructor
        // -------------------------------------------------------------------------

        /// <summary>
        /// Initialises a new <see cref="RequireUserPermissionAttribute"/> that
        /// requires the invoking user to hold the specified permission flags.
        /// </summary>
        /// <param name="permissions">
        /// One or more <see cref="DiscordPermission"/> values combined with the
        /// bitwise OR operator.  The user must possess <b>all</b> specified flags
        /// (unless they hold <see cref="DiscordPermission.Administrator"/>).
        /// </param>
        public RequireUserPermissionAttribute(DiscordPermission permissions)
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
            ulong effectivePerms = context.UserPermissions;

            if (context is CordSharp.Core.Commands.PreconditionContextAdapter adapter &&
                adapter.CoreContext.Interaction == null && context.GuildId.HasValue)
                effectivePerms = await adapter.CoreContext.Client.GetChannelMemberPermissionsAsync(context.ChannelId, context.UserId).ConfigureAwait(false);

            // Administrator bypasses all permission checks.
            if (HasFlag(effectivePerms, (ulong)DiscordPermission.Administrator))
                return PreconditionResult.FromSuccess();

            ulong required = (ulong)_requiredPermissions;

            if ((effectivePerms & required) == required)
                return PreconditionResult.FromSuccess();

            // Identify which specific flags are missing for a precise error message.
            string missingNames = BuildMissingPermissionNames(effectivePerms, required);

            return PreconditionResult.FromError(
                $"You are missing the following permission(s) to run this command: {missingNames}.",
                PreconditionErrorType.MissingUserPermission);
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
