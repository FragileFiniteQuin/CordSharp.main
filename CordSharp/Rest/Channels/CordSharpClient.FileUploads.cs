using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using CordSharp.Core.Models;

namespace CordSharp.Core
{
    public sealed partial class CordSharpClient
    {
        #region File Uploads

        /// <summary>
        /// Reads a file from the local filesystem and dispatches it as a
        /// Discord message attachment.
        ///
        /// <para>
        /// This overload is a convenience wrapper that resolves the file path,
        /// reads the raw bytes, and delegates to the
        /// <see cref="SendFileAsync(ulong,byte[],string,string?,CancellationToken)"/>
        /// overload for the actual multipart dispatch.
        /// </para>
        /// </summary>
        /// <param name="channelId">Target channel Snowflake ID.</param>
        /// <param name="filePath">Absolute or relative path to an existing file.</param>
        /// <param name="content">Optional plain-text caption above the attachment.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The materialised <see cref="DiscordMessage"/>.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="filePath"/> is null, whitespace, or
        /// does not point to an existing file.
        /// </exception>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordMessage?> SendFileAsync(
            ulong channelId,
            string filePath,
            string? content = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new ArgumentException(
                    "A valid path to an existing file must be provided.", nameof(filePath));

            await using var file = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
            return await SendFileAsync(channelId, file, Path.GetFileName(filePath), content, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Transmits a raw byte array to the target channel as a Discord
        /// message attachment via a multipart/form-data envelope.
        ///
        /// <para>
        /// All <see cref="ByteArrayContent"/> nodes are explicitly disposed
        /// after the response is consumed to prevent LOH accumulation under
        /// burst media workloads.
        /// </para>
        /// </summary>
        /// <param name="channelId">Target channel Snowflake ID.</param>
        /// <param name="fileBytes">Raw binary content of the file to attach.</param>
        /// <param name="fileName">Filename including extension (e.g., <c>report.pdf</c>).</param>
        /// <param name="content">Optional plain-text caption.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The materialised <see cref="DiscordMessage"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordMessage?> SendFileAsync(
            ulong channelId,
            byte[] fileBytes,
            string fileName,
            string? content = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(fileBytes);
            return await SendFileAsync(channelId, (ReadOnlyMemory<byte>)fileBytes, fileName, content, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>Uploads a memory segment without copying it into another byte array.</summary>
        /// <param name="channelId">Target channel Snowflake ID.</param>
        /// <param name="fileMemory">
        /// A <see cref="ReadOnlyMemory{T}"/> of bytes representing the file
        /// content.  The underlying buffer must remain valid for the duration
        /// of the send operation.
        /// </param>
        /// <param name="fileName">Filename including extension.</param>
        /// <param name="content">Optional plain-text caption.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The materialised <see cref="DiscordMessage"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordMessage?> SendFileAsync(
            ulong channelId,
            ReadOnlyMemory<byte> fileMemory,
            string fileName,
            string? content = null,
            CancellationToken cancellationToken = default)
        {
            return await UploadAsync(channelId, new ReadOnlyMemoryContent(fileMemory), fileName, content, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>Uploads the remaining bytes of a readable stream. The caller retains ownership.</summary>
        public async Task<DiscordMessage?> SendFileAsync(ulong channelId, Stream fileStream, string fileName,
            string? content = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(fileStream);
            ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
            if (!fileStream.CanRead) throw new ArgumentException("Upload fileStream must be readable.", nameof(fileStream));

            if (!fileStream.CanSeek)
            {
                // A retry must send identical bytes even when the source cannot rewind.
                string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
                await using var spool = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                    81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
                await fileStream.CopyToAsync(spool, cancellationToken).ConfigureAwait(false);
                spool.Position = 0;
                return await SendFileAsync(channelId, spool, fileName, content, cancellationToken).ConfigureAwait(false);
            }

            return await UploadAsync(channelId, new ReplayableFileContent(fileStream), fileName, content, cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task<DiscordMessage?> UploadAsync(ulong channelId, HttpContent file, string fileName,
            string? content, CancellationToken cancellationToken)
        {
            using var ownedFile = file;
            ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            using var multipart = new MultipartFormDataContent();
            multipart.Add(new StringContent(JsonSerializer.Serialize(new { content }, _jsonOptions),
                System.Text.Encoding.UTF8, "application/json"), "payload_json");
            multipart.Add(file, "files[0]", fileName);
            return await SendAndDeserializeAsync<DiscordMessage>(HttpMethod.Post, $"channels/{channelId}/messages",
                multipart, cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        private sealed class ReplayableFileContent(Stream source) : HttpContent
        {
            private readonly long _start = source.Position;

            protected override Task SerializeToStreamAsync(Stream destination, TransportContext? context) =>
                SerializeToStreamAsync(destination, context, CancellationToken.None);

            protected override Task SerializeToStreamAsync(Stream destination, TransportContext? context, CancellationToken cancellationToken)
            {
                source.Position = _start;
                return source.CopyToAsync(destination, cancellationToken);
            }

            protected override bool TryComputeLength(out long length)
            {
                length = source.Length - _start;
                return true;
            }
        }

        #endregion
    }
}
