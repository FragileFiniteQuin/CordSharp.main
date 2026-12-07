// =============================================================================
//  CommandAttribute.cs — Command Metadata & Middleware Pipeline Definitions
//  Target Runtime  : .NET 8 / .NET 9
//  Namespace       : CordSharp.Core.Commands
//  Author          : CordSharp Architecture Team
// =============================================================================

using System;

namespace CordSharp.Core.Commands
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class CommandAttribute : Attribute
    {
        public string Name { get; }

        public CommandAttribute(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Command trigger name cannot be null or empty.", nameof(name));

            Name = name.ToLowerInvariant();
        }
    }
}