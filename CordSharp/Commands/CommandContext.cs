// =============================================================================
//  CommandContext.cs — Operational Context for Command & Interaction Execution
//  Target Runtime  : .NET 8 / .NET 9
//  Namespace       : CordSharp.Core.Models
//  Author          : CordSharp Architecture Team
//  Version         : 2.1.0 (Unified Interaction & Prefix Execution Engine)
// =============================================================================

using System;
using System.Threading.Tasks;

namespace CordSharp.Core.Models
{
    /// <summary>
    /// Represents the execution context of a command or component interaction, 
    /// encapsulating the message/interaction payload and providing unified REST integration hooks.
    /// </summary>
    public class CommandContext
    {
        /// <summary>
        /// Gets the message associated with the current context.
        /// </summary>
        public DiscordMessage Message { get; init; }

        /// <summary>
        /// Gets or sets the interaction associated with this context, if triggered via a component or application command.
        /// </summary>
        public DiscordInteraction? Interaction { get; set; }

        private readonly CordSharpClient _restClient;

        /// <summary>
        /// Gets the underlying REST transport client instance.
        /// </summary>
        public CordSharpClient Client => _restClient;

        /// <summary>
        /// Strongly-typed resolution of the active channel ID from the interaction or the message payload context.
        /// </summary>
        public ulong ChannelId
        {
            get
            {
                return Interaction != null && Interaction.ChannelId != 0
                    ? Interaction.ChannelId
                    : Message.ChannelId;
            }
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="CommandContext"/> class.
        /// </summary>
        /// <param name="message">The inbound text message boundary packet.</param>
        /// <param name="restClient">The downstream HTTP REST consumer node.</param>
        public CommandContext(DiscordMessage message, CordSharpClient restClient)
        {
            Message = message ?? throw new ArgumentNullException(nameof(message));
            _restClient = restClient ?? throw new ArgumentNullException(nameof(restClient));
        }

        /// <summary>Creates a command context from a Gateway interaction.</summary>
        public CommandContext(DiscordInteraction interaction, CordSharpClient restClient)
            : this(interaction?.Message ?? new DiscordMessage(), restClient)
        {
            Interaction = interaction ?? throw new ArgumentNullException(nameof(interaction));
        }

        private int _initialResponse;
        public bool HasResponded => System.Threading.Volatile.Read(ref _initialResponse) == 2;

        public Task DeferAsync(bool ephemeral = false) =>
            SendInitialAsync(5, new { flags = ephemeral ? 64 : 0 });

        public Task<DiscordMessage?> EditOriginalAsync(DiscordMessageBuilder builder) =>
            Client.EditInteractionResponseAsync(RequireInteraction().ApplicationId, RequireInteraction().Token, builder);

        public Task<DiscordMessage?> FollowupAsync(DiscordMessageBuilder builder) =>
            Client.CreateFollowupMessageAsync(RequireInteraction().ApplicationId, RequireInteraction().Token, builder);

        private DiscordInteraction RequireInteraction() =>
            Interaction ?? throw new InvalidOperationException("This operation requires an interaction.");

        public Task RespondAsync(DiscordMessageBuilder message, bool ephemeral = false, CancellationToken cancellationToken = default)
        {
            if (Interaction == null) return Client.SendComplexMessageAsync(ChannelId, message, cancellationToken);
            return AcknowledgeAsync(interaction => Client.SendBuiltMessageAsync(HttpMethod.Post,
                $"interactions/{interaction.Id}/{interaction.Token}/callback", message, cancellationToken, interactionCallback: true, ephemeral: ephemeral));
        }

        public Task ShowModalAsync(string customId, string title, params DiscordComponent[] components)
        {
            if (customId is not { Length: >= 1 and <= 100 } || title is not { Length: >= 1 and <= 45 })
                throw new ArgumentException("Invalid modal identifier or title.");
            if (components is not { Length: >= 1 and <= 5 } || components.Any(c => c is not (DiscordLabel or DiscordTextDisplay)))
                throw new ArgumentException("Supply one to five labels or text displays.");
            var fieldIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var component in components)
            {
                if (component is DiscordTextDisplay display)
                {
                    if (display.Content is not { Length: >= 1 and <= 4000 })
                        throw new ArgumentException("Modal text displays require 1–4000 characters.");
                    continue;
                }

                var label = (DiscordLabel)component;
                if (label.Label is not { Length: >= 1 and <= 45 } || label.Description?.Length > 100)
                    throw new ArgumentException("Invalid modal label or description length.");
                string? fieldId = label.Component switch
                {
                    DiscordTextInput input => input.CustomId,
                    DiscordFileUpload upload when upload.FileTypes?.Count is null or <= 10 => upload.CustomId,
                    DiscordSelectMenu menu => menu.CustomId,
                    DiscordRadioGroup group when group.Options is { Count: >= 2 and <= 10 } => group.CustomId,
                    DiscordCheckboxGroup group when group.Options is { Count: >= 1 and <= 10 } => group.CustomId,
                    DiscordCheckbox checkbox => checkbox.CustomId,
                    _ => null
                };
                if (fieldId is not { Length: >= 1 and <= 100 } || !fieldIds.Add(fieldId))
                    throw new ArgumentException("Modal fields require valid components and unique custom IDs.");
            }
            return SendInitialAsync(9, new { custom_id = customId, title, components });
        }

        private Task SendInitialAsync(int type, object data) => AcknowledgeAsync(interaction =>
            Client.SendInteractionResponseAsync(interaction.Id, interaction.Token, type, data));

        private async Task AcknowledgeAsync(Func<DiscordInteraction, Task> send)
        {
            var interaction = RequireInteraction();
            if (System.Threading.Interlocked.CompareExchange(ref _initialResponse, 1, 0) != 0)
                throw new InvalidOperationException("The interaction already has an initial response in progress or completed.");
            try
            {
                await send(interaction).ConfigureAwait(false);
                System.Threading.Volatile.Write(ref _initialResponse, 2);
            }
            catch
            {
                System.Threading.Volatile.Write(ref _initialResponse, 0);
                throw;
            }
        }

        public async Task ReplyAsync(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                throw new ArgumentException("Reply content cannot be null or empty.", nameof(content));

            await _restClient.SendMessageAsync(ChannelId, content).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously responds to the incoming interaction if present, falling back to a channel message if invoked via prefix.
        /// Prevents Discord UI interaction timeouts and safely manages ephemeral state flags.
        /// </summary>
        /// <param name="content">The message content array to display to the target entity.</param>
        /// <param name="ephemeral">When set to <see langword="true"/>, forces the interaction payload visibility to the invoking user only.</param>
        public async Task RespondAsync(string content, bool ephemeral = false)
        {
            if (string.IsNullOrWhiteSpace(content))
                return;

            if (Interaction != null)
            {
                // Discord interaction flag mapping rule: 1 << 6 (64) forces a confidential/ephemeral structural overlay
                var payload = new
                {
                    content = content,
                    flags = ephemeral ? 64 : 0
                };

                // Opcode 4 represents CHANNEL_MESSAGE_WITH_SOURCE as specified by the active Discord API v10 boundaries
                await SendInitialAsync(4, payload).ConfigureAwait(false);
            }
            else
            {
                await ReplyAsync(content).ConfigureAwait(false);
            }
        }
    }
}
