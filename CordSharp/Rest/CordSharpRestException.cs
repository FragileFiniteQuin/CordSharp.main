using System;
using System.Net;

namespace CordSharp.Core.Models
{
    /// <summary>
    /// Exception thrown when the Discord API surfaces a non-2xx response matrix.
    /// </summary>
    public class CordSharpRestException : System.Net.Http.HttpRequestException
    {
        public new HttpStatusCode StatusCode { get; }
        public string Method { get; }
        public string Endpoint { get; }
        public string RawErrorBody { get; }

        public CordSharpRestException(HttpStatusCode statusCode, string method, string endpoint, string rawErrorBody)
            : base($"Discord API Error [{(int)statusCode} {statusCode}] on {method} {endpoint}", null, statusCode)
        {
            StatusCode = statusCode;
            Method = method;
            Endpoint = endpoint;
            RawErrorBody = rawErrorBody;
        }
    }
}
