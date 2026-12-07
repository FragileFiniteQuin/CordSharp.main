using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CordSharp.Core.Models;

namespace CordSharp.Core
{
    public sealed partial class CordSharpClient
    {
        #region Auto-Moderation

        public async Task<List<AutoModRule>?> GetAutoModRulesAsync(
            ulong guildId,
            CancellationToken cancellationToken = default)
        {
            string endpoint = $"guilds/{guildId}/auto-moderation/rules";
            return await SendAndDeserializeAsync<List<AutoModRule>>(
                HttpMethod.Get, 
                endpoint, 
                null, 
                null, 
                cancellationToken).ConfigureAwait(false);
        }

        public async Task<AutoModRule?> GetAutoModRuleAsync(
            ulong guildId,
            ulong ruleId,
            CancellationToken cancellationToken = default)
        {
            string endpoint = $"guilds/{guildId}/auto-moderation/rules/{ruleId}";
            return await SendAndDeserializeAsync<AutoModRule>(
                HttpMethod.Get, 
                endpoint, 
                null, 
                null, 
                cancellationToken).ConfigureAwait(false);
        }

        public async Task<AutoModRule?> CreateAutoModRuleAsync(
            ulong guildId,
            AutoModRule rule,
            string? auditLogReason = null,
            CancellationToken cancellationToken = default)
        {
            string endpoint = $"guilds/{guildId}/auto-moderation/rules";
            return await SendAndDeserializeAsync<AutoModRule>(
                HttpMethod.Post, 
                endpoint, 
                rule, 
                auditLogReason, 
                cancellationToken).ConfigureAwait(false);
        }

        public async Task<AutoModRule?> ModifyAutoModRuleAsync(
            ulong guildId,
            ulong ruleId,
            AutoModRule rule,
            string? auditLogReason = null,
            CancellationToken cancellationToken = default)
        {
            string endpoint = $"guilds/{guildId}/auto-moderation/rules/{ruleId}";
            return await SendAndDeserializeAsync<AutoModRule>(
                HttpMethod.Patch, 
                endpoint, 
                rule, 
                auditLogReason, 
                cancellationToken).ConfigureAwait(false);
        }

        public async Task DeleteAutoModRuleAsync(
            ulong guildId,
            ulong ruleId,
            string? auditLogReason = null,
            CancellationToken cancellationToken = default)
        {
            string endpoint = $"guilds/{guildId}/auto-moderation/rules/{ruleId}";
            using var response = await SendAsync(
                HttpMethod.Delete, 
                endpoint, 
                null, 
                auditLogReason, 
                cancellationToken).ConfigureAwait(false);
        }

        #endregion
    }
}
