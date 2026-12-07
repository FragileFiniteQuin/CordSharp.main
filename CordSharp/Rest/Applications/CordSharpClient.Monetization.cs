using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CordSharp.Core.Models;

namespace CordSharp.Core
{
    public sealed partial class CordSharpClient
    {
        #region Monetization

        public async Task<List<DiscordSKU>?> GetSKUsAsync(
            ulong applicationId,
            CancellationToken cancellationToken = default)
        {
            string endpoint = $"applications/{applicationId}/skus";
            return await SendAndDeserializeAsync<List<DiscordSKU>>(
                HttpMethod.Get, 
                endpoint, 
                null, 
                null, 
                cancellationToken).ConfigureAwait(false);
        }

        public async Task<List<DiscordEntitlement>?> GetEntitlementsAsync(
            ulong applicationId,
            ulong? userId = null,
            ulong? guildId = null,
            ulong? skuId = null,
            CancellationToken cancellationToken = default)
        {
            // Build query parameters
            var query = new List<string>();
            if (userId.HasValue) query.Add($"user_id={userId.Value}");
            if (guildId.HasValue) query.Add($"guild_id={guildId.Value}");
            if (skuId.HasValue) query.Add($"sku_ids={skuId.Value}");

            string queryString = query.Count > 0 ? "?" + string.Join("&", query) : string.Empty;
            string endpoint = $"applications/{applicationId}/entitlements{queryString}";

            return await SendAndDeserializeAsync<List<DiscordEntitlement>>(
                HttpMethod.Get, 
                endpoint, 
                null, 
                null, 
                cancellationToken).ConfigureAwait(false);
        }

        public async Task ConsumeEntitlementAsync(
            ulong applicationId,
            ulong entitlementId,
            CancellationToken cancellationToken = default)
        {
            string endpoint = $"applications/{applicationId}/entitlements/{entitlementId}/consume";
            using var response = await SendAsync(
                HttpMethod.Post, 
                endpoint, 
                null, 
                null, 
                cancellationToken).ConfigureAwait(false);
        }

        public async Task<DiscordEntitlement?> CreateTestEntitlementAsync(
            ulong applicationId,
            ulong skuId,
            ulong ownerId,
            int ownerType, // 1 = Guild, 2 = User
            CancellationToken cancellationToken = default)
        {
            string endpoint = $"applications/{applicationId}/entitlements";
            var payload = new
            {
                sku_id = skuId.ToString(),
                owner_id = ownerId.ToString(),
                owner_type = ownerType
            };

            return await SendAndDeserializeAsync<DiscordEntitlement>(
                HttpMethod.Post, 
                endpoint, 
                payload, 
                null, 
                cancellationToken).ConfigureAwait(false);
        }

        public async Task DeleteTestEntitlementAsync(
            ulong applicationId,
            ulong entitlementId,
            CancellationToken cancellationToken = default)
        {
            string endpoint = $"applications/{applicationId}/entitlements/{entitlementId}";
            using var response = await SendAsync(
                HttpMethod.Delete, 
                endpoint, 
                null, 
                null, 
                cancellationToken).ConfigureAwait(false);
        }

        #endregion
    }
}
