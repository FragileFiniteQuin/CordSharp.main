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
        #region Disposal

        /// <summary>
        /// Releases the managed resources owned by this instance, including the
        /// underlying <see cref="HttpClient"/>, the <see cref="_routeGates"/>
        /// <see cref="SemaphoreSlim"/>, and the bucket-state dictionaries.
        ///
        /// <para>
        /// After disposal, any in-flight requests routed through this instance
        /// will be cancelled by the <see cref="HttpClient"/> infrastructure.
        /// Callers must not invoke any methods on this instance after
        /// <see cref="Dispose"/> has been called.
        /// </para>
        /// </summary>
        public void Dispose()
        {
            _httpClient.Dispose();
            foreach (var gate in _routeGates) gate.Dispose();
        }

        #endregion
    }
}
