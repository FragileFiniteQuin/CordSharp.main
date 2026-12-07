// =============================================================================
// CordSharp - A high-performance, zero-allocation .NET 8/9 Discord bot library
// =============================================================================
// File        : ParameterPreconditionAttribute.cs
// Namespace   : CordSharp.Core.Preconditions
// Description : Abstract base attribute for parameter-level preconditions.
//               Applied directly to individual command method parameters to
//               validate resolved argument values before command execution.
// Author      : CordSharp Contributors
// License     : MIT
// =============================================================================

using System;
using System.Reflection;
using System.Threading.Tasks;

namespace CordSharp.Core.Preconditions
{
    // =========================================================================
    // ParameterPreconditionAttribute
    // =========================================================================

    /// <summary>
    /// Abstract base attribute for preconditions that operate at the granularity
    /// of a single command parameter rather than the command or module as a whole.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Parameter preconditions are evaluated by
    /// <see cref="PreconditionPipelineExecutor"/> as the final stage of the
    /// three-tier hierarchy (Module → Method → Parameter).  They receive the
    /// already-parsed argument value so they can enforce domain constraints such
    /// as minimum/maximum numeric ranges, non-empty strings, or entity existence.
    /// </para>
    /// <para>
    /// Like <see cref="PreconditionAttribute"/>, this base class exposes an
    /// <see cref="IServiceProvider"/> parameter so that implementations can reach
    /// into the DI container for validators, repositories, or other services.
    /// </para>
    /// <para>
    /// The <see cref="Group"/> property mirrors the behaviour documented on
    /// <see cref="PreconditionAttribute.Group"/>: attributes sharing the same
    /// group name on the same parameter use OR logic; those with different (or no)
    /// group names use AND logic.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// public sealed class MinLengthAttribute : ParameterPreconditionAttribute
    /// {
    ///     private readonly int _min;
    ///     public MinLengthAttribute(int min) => _min = min;
    ///
    ///     public override Task&lt;PreconditionResult&gt; CheckAsync(
    ///         CommandContext context, object? value,
    ///         ParameterInfo parameter, IServiceProvider services,
    ///         CommandMetadata command)
    ///     {
    ///         if (value is string s &amp;&amp; s.Length >= _min)
    ///             return Task.FromResult(PreconditionResult.FromSuccess());
    ///
    ///         return Task.FromResult(PreconditionResult.FromError(
    ///             $"Parameter '{parameter.Name}' must be at least {_min} characters.",
    ///             PreconditionErrorType.InvalidParameter));
    ///     }
    /// }
    ///
    /// // Usage:
    /// public async Task EchoAsync([MinLength(3)] string message) { ... }
    /// </code>
    /// </example>
    [AttributeUsage(
        AttributeTargets.Parameter,
        AllowMultiple = true,
        Inherited = true)]
    public abstract class ParameterPreconditionAttribute : Attribute
    {
        // -------------------------------------------------------------------------
        // Properties
        // -------------------------------------------------------------------------

        /// <summary>
        /// Gets or sets an optional group identifier that controls OR/AND evaluation
        /// semantics when multiple parameter preconditions decorate the same parameter.
        /// </summary>
        /// <value>
        /// Attributes sharing the same non-<see langword="null"/> group name on a
        /// single parameter are evaluated with <b>OR</b> logic. Attributes with
        /// distinct or <see langword="null"/> group names are evaluated with
        /// <b>AND</b> logic.
        /// </value>
        public string? Group { get; set; }

        // -------------------------------------------------------------------------
        // Abstract Method
        // -------------------------------------------------------------------------

        /// <summary>
        /// Asynchronously determines whether the resolved argument value satisfies
        /// this parameter precondition.
        /// </summary>
        /// <param name="context">
        /// The <see cref="CommandContext"/> for the current invocation.
        /// </param>
        /// <param name="value">
        /// The parsed, type-converted argument value for the decorated parameter.
        /// May be <see langword="null"/> for optional parameters that were omitted.
        /// </param>
        /// <param name="parameter">
        /// The <see cref="ParameterInfo"/> reflected from the command method,
        /// providing the parameter name, declared type, and any additional custom
        /// attributes for richer error messages.
        /// </param>
        /// <param name="services">
        /// The <see cref="IServiceProvider"/> scoped to this request, enabling
        /// resolution of DI-registered validators or repositories.
        /// </param>
        /// <param name="command">
        /// Metadata about the command that owns the decorated parameter.
        /// </param>
        /// <returns>
        /// A <see cref="Task{TResult}"/> resolving to a <see cref="PreconditionResult"/>
        /// that signals whether the value is acceptable.
        /// </returns>
        public abstract Task<PreconditionResult> CheckAsync(
            CommandContext context,
            object? value,
            ParameterInfo parameter,
            IServiceProvider services,
            CommandMetadata command);
    }
}