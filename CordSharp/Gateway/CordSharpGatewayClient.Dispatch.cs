using System.Text.Json;
using CordSharp.Core.Models;

namespace CordSharp.Core.Gateway
{
    public sealed partial class CordSharpGatewayClient
    {
        private async Task HandleDispatchAsync(JsonElement root)
        {
            if (!root.TryGetProperty("t"u8, out JsonElement eventNameElement) || eventNameElement.ValueKind != JsonValueKind.String)
                return;

            if (DispatchReceived is { } handlers && root.TryGetProperty("d", out var payload))
            {
                long? sequence = root.TryGetProperty("s", out var number) && number.ValueKind == JsonValueKind.Number
                    ? number.GetInt64() : null;
                await SafeInvokeEvent(handlers, new GatewayDispatch(eventNameElement.GetString()!, sequence, payload.Clone()), nameof(DispatchReceived));
            }

            bool voteAdded = eventNameElement.ValueEquals("MESSAGE_POLL_VOTE_ADD"u8);
            if (voteAdded || eventNameElement.ValueEquals("MESSAGE_POLL_VOTE_REMOVE"u8))
            {
                if (PollVoteChanged is { } voteHandlers && root.GetProperty("d").Deserialize<DiscordPollVote>() is { } vote)
                    await SafeInvokeEvent(voteHandlers, vote, voteAdded, nameof(PollVoteChanged));
                return;
            }

            if (eventNameElement.ValueEquals("READY"u8))
            {
                if (root.TryGetProperty("d"u8, out JsonElement readyData))
                {
                    if (readyData.TryGetProperty("session_id"u8, out JsonElement sessionIdElement))
                        _sessionId = sessionIdElement.GetString();

                    if (readyData.TryGetProperty("resume_gateway_url"u8, out var resumeUrl) &&
                        Uri.TryCreate(resumeUrl.GetString(), UriKind.Absolute, out var uri) &&
                        uri.Scheme == "wss" && (uri.Host == "discord.gg" || uri.Host.EndsWith(".discord.gg", StringComparison.OrdinalIgnoreCase)))
                        _resumeUri = new UriBuilder(uri) { Query = "v=10&encoding=json" }.Uri;

                    if (readyData.TryGetProperty("guilds"u8, out JsonElement guildsElement) && guildsElement.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement guildArrayElement in guildsElement.EnumerateArray())
                        {
                            if (guildArrayElement.TryGetProperty("id"u8, out JsonElement gIdEl) &&
                                ulong.TryParse(gIdEl.GetString(), out ulong guildId))
                            {
                                var partialGuild = new DiscordGuild { Id = guildId.ToString() };
                                _cache.UpdateGuild(guildId, partialGuild);
                            }
                        }
                        Logged?.Invoke($"READY | CACHE NODES: {_cache.CacheCount}", LogSeverity.Info);
                    }

                    if (Ready != null && readyData.TryGetProperty("user"u8, out JsonElement userElement))
                    {
                        var botUser = DeserializeElement<DiscordUser>(userElement);
                        if (botUser != null) await SafeInvokeEvent(Ready, botUser, "Ready");
                    }
                }
                return;
            }

            if (eventNameElement.ValueEquals("MESSAGE_CREATE"u8))
            {
                if (!root.TryGetProperty("d"u8, out JsonElement messageData)) return;

                DiscordMessage? message = DeserializeElement<DiscordMessage>(messageData);
                if (message is not null)
                {
                    _cache.AddMessage(message);
                    if (MessageCreated is not null) await SafeInvokeEvent(MessageCreated, message, "MessageCreated");
                }
                return;
            }

            if (eventNameElement.ValueEquals("MESSAGE_UPDATE"u8))
            {
                if (!root.TryGetProperty("d"u8, out JsonElement messageData)) return;

                DiscordMessage? message = DeserializeElement<DiscordMessage>(messageData);
                if (message is not null)
                {
                    _cache.UpdateMessage(message, messageData);
                    if (MessageUpdated is not null) await SafeInvokeEvent(MessageUpdated, message, "MessageUpdated");
                }
                return;
            }

            if (eventNameElement.ValueEquals("MESSAGE_DELETE"u8))
            {
                if (!root.TryGetProperty("d"u8, out JsonElement deleteData)) return;

                if (deleteData.TryGetProperty("channel_id"u8, out JsonElement cIdEl) && ulong.TryParse(cIdEl.GetString(), out ulong channelId) &&
                    deleteData.TryGetProperty("id"u8, out JsonElement idEl) && ulong.TryParse(idEl.GetString(), out ulong messageId))
                {
                    _cache.RemoveMessage(messageId);
                    if (MessageDeleted is not null) await SafeInvokeEvent(MessageDeleted, channelId, messageId, "MessageDeleted");
                }
                return;
            }

            if (eventNameElement.ValueEquals("INTERACTION_CREATE"u8))
            {
                if (InteractionCreated is null || !root.TryGetProperty("d"u8, out JsonElement interactionData)) return;

                DiscordInteraction? interaction = DeserializeElement<DiscordInteraction>(interactionData, SnakeCaseOptions);
                if (interaction is not null) await SafeInvokeEvent(InteractionCreated, interaction, "InteractionCreated");
                return;
            }

            if (eventNameElement.ValueEquals("GUILD_UPDATE"u8))
            {
                var guild = root.GetProperty("d").Deserialize<DiscordGuild>();
                if (guild != null && ulong.TryParse(guild.Id, out var id))
                {
                    _cache.UpdateGuild(id, guild);
                    if (GuildUpdated != null) await SafeInvokeEvent(GuildUpdated, guild, "GuildUpdated");
                }
                return;
            }
            if (eventNameElement.ValueEquals("GUILD_DELETE"u8))
            {
                var data = root.GetProperty("d");
                ulong guild = ulong.Parse(data.GetProperty("id").GetString()!);
                bool unavailable = data.TryGetProperty("unavailable", out var flag) && flag.ValueKind == JsonValueKind.True;
                if (!unavailable) _cache.RemoveGuild(guild);
                if (GuildDeleted != null) await SafeInvokeEvent(GuildDeleted, guild, unavailable, "GuildDeleted");
                return;
            }
            if (eventNameElement.ValueEquals("MESSAGE_DELETE_BULK"u8))
            {
                var data = root.GetProperty("d");
                ulong channel = ulong.Parse(data.GetProperty("channel_id").GetString()!);
                var ids = data.GetProperty("ids").EnumerateArray().Select(item => ulong.Parse(item.GetString()!)).ToArray();
                foreach (ulong id in ids) _cache.RemoveMessage(id);
                if (MessagesBulkDeleted != null) await SafeInvokeEvent(MessagesBulkDeleted, channel, (IReadOnlyList<ulong>)ids, "MessagesBulkDeleted");
                return;
            }
            if (eventNameElement.ValueEquals("GUILD_MEMBER_UPDATE"u8))
            {
                var data = root.GetProperty("d");
                var member = data.Deserialize<DiscordGuildMember>();
                if (GuildMemberUpdated != null && member != null && ulong.TryParse(data.GetProperty("guild_id").GetString(), out var guild))
                    await SafeInvokeEvent(GuildMemberUpdated, guild, member, "GuildMemberUpdated");
                return;
            }

            if (eventNameElement.ValueEquals("GUILD_MEMBER_ADD"u8))
            {
                if (GuildMemberAdded is null || !root.TryGetProperty("d"u8, out JsonElement memberData)) return;

                if (memberData.TryGetProperty("guild_id"u8, out JsonElement guildIdElement) &&
                    ulong.TryParse(guildIdElement.GetString(), out ulong guildId))
                {
                    var member = DeserializeElement<DiscordGuildMember>(memberData);
                    if (member is not null) await SafeInvokeEvent(GuildMemberAdded, guildId, member, "GuildMemberAdded");
                }
                return;
            }

            if (eventNameElement.ValueEquals("GUILD_MEMBER_REMOVE"u8))
            {
                if (GuildMemberRemoved is null || !root.TryGetProperty("d"u8, out JsonElement removeData)) return;

                if (removeData.TryGetProperty("guild_id"u8, out JsonElement gIdElement) && ulong.TryParse(gIdElement.GetString(), out ulong guildId) &&
                    removeData.TryGetProperty("user"u8, out JsonElement userElement) && userElement.TryGetProperty("id"u8, out JsonElement idElement) &&
                    ulong.TryParse(idElement.GetString(), out ulong userId))
                {
                    await SafeInvokeEvent(GuildMemberRemoved, guildId, userId, "GuildMemberRemoved");
                }
                return;
            }

            if (eventNameElement.ValueEquals("VOICE_SERVER_UPDATE"u8))
            {
                if (VoiceServerUpdated is { } voiceHandlers &&
                    root.GetProperty("d").Deserialize<DiscordVoiceServerUpdate>() is { } update)
                    await SafeInvokeEvent(voiceHandlers, update, nameof(VoiceServerUpdated));
                return;
            }

            if (eventNameElement.ValueEquals("VOICE_STATE_UPDATE"u8))
            {
                if (VoiceStateUpdated is not null && root.TryGetProperty("d"u8, out JsonElement voiceData))
                    await SafeInvokeEvent(VoiceStateUpdated, voiceData.Clone(), "VoiceStateUpdated");
                return;
            }

            if (eventNameElement.ValueEquals("CHANNEL_CREATE"u8) ||
                eventNameElement.ValueEquals("CHANNEL_UPDATE"u8) ||
                eventNameElement.ValueEquals("CHANNEL_DELETE"u8))
            {
                if (!root.TryGetProperty("d"u8, out JsonElement channelData)) return;
                var channel = DeserializeElement<DiscordChannel>(channelData);
                string action = eventNameElement.GetString()?.Split('_').LastOrDefault() ?? "UNKNOWN";

                if (channel is not null && ulong.TryParse(channel.Id, out ulong id))
                {
                    if (action == "DELETE") _cache.RemoveChannel(id);
                    else _cache.UpdateChannel(id, channel);
                    if (ChannelStateUpdated != null) await SafeInvokeEvent(ChannelStateUpdated, channel, action, "ChannelStateUpdated");
                }
                return;
            }

            if (eventNameElement.ValueEquals("GUILD_ROLE_CREATE"u8) ||
                eventNameElement.ValueEquals("GUILD_ROLE_UPDATE"u8) ||
                eventNameElement.ValueEquals("GUILD_ROLE_DELETE"u8))
            {
                if (GuildRoleUpdated is null || !root.TryGetProperty("d"u8, out JsonElement roleData)) return;

                if (eventNameElement.ValueEquals("GUILD_ROLE_DELETE"u8) &&
                    roleData.TryGetProperty("role_id", out var deletedRole) &&
                    ulong.TryParse(roleData.GetProperty("guild_id").GetString(), out var deletedGuild))
                {
                    await SafeInvokeEvent(GuildRoleUpdated, deletedGuild, new DiscordRole { Id = deletedRole.GetString()! }, "DELETE", "GuildRoleUpdated");
                    return;
                }
                if (roleData.TryGetProperty("guild_id"u8, out JsonElement guildIdEl) &&
                    ulong.TryParse(guildIdEl.GetString(), out ulong guildRoleGuildId) &&
                    roleData.TryGetProperty("role"u8, out JsonElement roleObj))
                {
                    var role = DeserializeElement<DiscordRole>(roleObj);
                    string action = eventNameElement.GetString()?.Split('_').LastOrDefault() ?? "UNKNOWN";

                    if (role is not null) await SafeInvokeEvent(GuildRoleUpdated, guildRoleGuildId, role, action, "GuildRoleUpdated");
                }
                return;
            }

            if (eventNameElement.ValueEquals("GUILD_CREATE"u8))
            {
                if (!root.TryGetProperty("d"u8, out JsonElement guildData)) return;

                var guild = DeserializeElement<DiscordGuild>(guildData);
                if (guild is not null && ulong.TryParse(guild.Id, out ulong guildId))
                {
                    _cache.UpdateGuild(guildId, guild);

                    if (guildData.TryGetProperty("channels"u8, out JsonElement channelsElement) && channelsElement.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement channelJson in channelsElement.EnumerateArray())
                        {
                            var channel = DeserializeElement<DiscordChannel>(channelJson);
                            if (channel is not null && ulong.TryParse(channel.Id, out ulong channelIdStr))
                            {
                                channel.GuildId = guild.Id;
                                _cache.UpdateChannel(channelIdStr, channel);
                            }
                        }
                    }
                }
            }

            if (eventNameElement.ValueEquals("THREAD_CREATE"u8) ||
                eventNameElement.ValueEquals("THREAD_UPDATE"u8) ||
                eventNameElement.ValueEquals("THREAD_DELETE"u8))
            {
                if (ThreadStateUpdated is null || !root.TryGetProperty("d"u8, out JsonElement threadData)) return;
                var thread = DeserializeElement<DiscordThread>(threadData);
                string action = eventNameElement.GetString()?.Split('_').LastOrDefault() ?? "UNKNOWN";

                if (thread is not null) await SafeInvokeEvent(ThreadStateUpdated, thread, action, "ThreadStateUpdated");
                return;
            }

            if (eventNameElement.ValueEquals("INVITE_CREATE"u8) ||
                eventNameElement.ValueEquals("INVITE_DELETE"u8))
            {
                if (InviteStateUpdated is null || !root.TryGetProperty("d"u8, out JsonElement inviteData)) return;
                var invite = DeserializeElement<DiscordInvite>(inviteData);
                string action = eventNameElement.GetString()?.Split('_').LastOrDefault() ?? "UNKNOWN";

                if (invite is not null) await SafeInvokeEvent(InviteStateUpdated, invite, action, "InviteStateUpdated");
                return;
            }

            if (eventNameElement.ValueEquals("MESSAGE_REACTION_ADD"u8) ||
                eventNameElement.ValueEquals("MESSAGE_REACTION_REMOVE"u8) ||
                eventNameElement.ValueEquals("MESSAGE_REACTION_REMOVE_ALL"u8))
            {
                if (MessageReactionUpdated is null || !root.TryGetProperty("d"u8, out JsonElement reactionData)) return;
                var reaction = DeserializeElement<DiscordReaction>(reactionData);
                string action = eventNameElement.GetString()?.Replace("MESSAGE_REACTION_", "") ?? "UNKNOWN";

                if (reaction is not null) await SafeInvokeEvent(MessageReactionUpdated, reaction, action, "MessageReactionUpdated");
                return;
            }

            if (eventNameElement.ValueEquals("PRESENCE_UPDATE"u8))
            {
                if (PresenceUpdated is not null && root.TryGetProperty("d"u8, out JsonElement presenceData))
                    await SafeInvokeEvent(PresenceUpdated, presenceData.Clone(), "PresenceUpdated");
                return;
            }

            if (eventNameElement.ValueEquals("TYPING_START"u8))
            {
                if (TypingStarted is not null && root.TryGetProperty("d"u8, out JsonElement typingData))
                    await SafeInvokeEvent(TypingStarted, typingData.Clone(), "TypingStarted");
                return;
            }
        }
    }
}
