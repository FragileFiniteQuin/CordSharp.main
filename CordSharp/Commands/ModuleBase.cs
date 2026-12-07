// =============================================================================
//  ModuleBase.cs — Contextual Foundation Abstract Base for Command Containers
//  Target Runtime  : .NET 8 / .NET 9
//  Namespace       : CordSharp.Core.Commands
//  Author          : CordSharp Architecture Team
// =============================================================================

using System;
using System.Threading.Tasks;
using CordSharp.Core.Models;

namespace CordSharp.Core.Commands
{
    public abstract class ModuleBase
    {
        private readonly System.Threading.AsyncLocal<CommandContext?> _context = new();

        public CommandContext Context
        {
            get => _context.Value ?? throw new InvalidOperationException("Command Context was accessed before pipeline initialization scope.");
            internal set => _context.Value = value;
        }

        protected async Task ReplyAsync(string content)
        {
            await Context.ReplyAsync(content).ConfigureAwait(false);
        }

        protected async Task RespondAsync(string content, bool ephemeral = false)
        {
            await Context.RespondAsync(content, ephemeral).ConfigureAwait(false);
        }
    }
}
