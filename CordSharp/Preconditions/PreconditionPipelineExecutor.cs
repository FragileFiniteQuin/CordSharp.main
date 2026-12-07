// =============================================================================
// CordSharp - A high-performance, zero-allocation .NET 8/9 Discord bot library
// =============================================================================
// File        : PreconditionPipelineExecutor.cs
// Namespace   : CordSharp.Core.Preconditions
// Description : Central execution engine for CordSharp's three-tier precondition
//               and middleware pipeline. Collects precondition attributes from the
//               module class, command method, and individual parameters, then
//               evaluates them in strict hierarchical order applying OR/AND group
//               logic. Designed to be called from CommandService.cs.
// Author      : CordSharp Contributors
// License     : MIT
// =============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace CordSharp.Core.Preconditions
{
    // =========================================================================
    // ResolvedParameter (internal DTO)
    // =========================================================================

    /// <summary>
    /// Carries a <see cref="System.Reflection.ParameterInfo"/> alongside its
    /// already-parsed runtime value so that <see cref="PreconditionPipelineExecutor"/>
    /// can pass both to <see cref="ParameterPreconditionAttribute.CheckAsync"/>.
    /// </summary>
    public sealed class ResolvedParameter
    {
        /// <summary>Gets the reflected parameter descriptor.</summary>
        public ParameterInfo ParameterInfo { get; }

        /// <summary>
        /// Gets the parsed runtime value for this parameter.  May be
        /// <see langword="null"/> for optional parameters that were omitted.
        /// </summary>
        public object? Value { get; }

        /// <summary>
        /// Initialises a new <see cref="ResolvedParameter"/> instance.
        /// </summary>
        /// <param name="parameterInfo">The reflected <see cref="System.Reflection.ParameterInfo"/>.</param>
        /// <param name="value">The resolved runtime value.</param>
        public ResolvedParameter(ParameterInfo parameterInfo, object? value)
        {
            ParameterInfo = parameterInfo ?? throw new ArgumentNullException(nameof(parameterInfo));
            Value = value;
        }
    }

    // =========================================================================
    // PreconditionPipelineExecutor
    // =========================================================================

    /// <summary>
    /// Orchestrates the three-tier precondition pipeline for a command invocation:
    /// <list type="number">
    ///   <item>
    ///     <term>Module (Class) preconditions</term>
    ///     <description>
    ///       Attributes on the declaring module type.  Failure here short-circuits
    ///       the entire pipeline — method and parameter checks are skipped.
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <term>Method (Command) preconditions</term>
    ///     <description>
    ///       Attributes on the command method itself.  Evaluated only if the module
    ///       tier passes.
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <term>Parameter preconditions</term>
    ///     <description>
    ///       <see cref="ParameterPreconditionAttribute"/> instances on individual
    ///       parameters.  Evaluated only if both earlier tiers pass.
    ///     </description>
    ///   </item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Group logic:</b>
    /// Preconditions with the same non-<see langword="null"/> <see cref="PreconditionAttribute.Group"/>
    /// value on the same target are evaluated with <b>OR</b> logic — the group is
    /// considered passed as soon as any one member returns success.  Distinct groups
    /// (or ungrouped attributes) are evaluated with <b>AND</b> logic — all must pass.
    /// </para>
    /// <para>
    /// <b>Consumption:</b>
    /// Call <see cref="ExecuteAsync"/> from <c>CommandService.cs</c> after argument
    /// parsing and before invoking the command method.
    /// </para>
    /// </remarks>
    public sealed class PreconditionPipelineExecutor
    {
        // =========================================================================
        // Public Entry Point
        // =========================================================================

        /// <summary>
        /// Asynchronously executes the full three-tier precondition pipeline for
        /// the supplied command invocation.
        /// </summary>
        /// <param name="context">
        /// The <see cref="CommandContext"/> representing the current invocation.
        /// </param>
        /// <param name="services">
        /// The DI <see cref="IServiceProvider"/> scoped to this request.
        /// </param>
        /// <param name="command">
        /// Metadata about the command being invoked, used to look up attributes
        /// and to pass to each precondition's check method.
        /// </param>
        /// <param name="moduleType">
        /// The <see cref="Type"/> of the module class that declares the command.
        /// </param>
        /// <param name="commandMethod">
        /// The <see cref="MethodInfo"/> of the command method.
        /// </param>
        /// <param name="resolvedParameters">
        /// An ordered collection of <see cref="ResolvedParameter"/> instances
        /// representing the parsed arguments for this invocation.  May be empty
        /// if the command has no parameters.
        /// </param>
        /// <returns>
        /// A <see cref="PreconditionResult"/> that is successful only when every
        /// tier of the pipeline passes.  On failure, the result contains the
        /// error message and type from the first failing check encountered.
        /// </returns>
        public async Task<PreconditionResult> ExecuteAsync(
            CommandContext context,
            IServiceProvider services,
            CommandMetadata command,
            Type moduleType,
            MethodInfo commandMethod,
            IEnumerable<ResolvedParameter> resolvedParameters)
        {
            if (context is null) throw new ArgumentNullException(nameof(context));
            if (services is null) throw new ArgumentNullException(nameof(services));
            if (command is null) throw new ArgumentNullException(nameof(command));
            if (moduleType is null) throw new ArgumentNullException(nameof(moduleType));
            if (commandMethod is null) throw new ArgumentNullException(nameof(commandMethod));
            if (resolvedParameters is null) throw new ArgumentNullException(nameof(resolvedParameters));

            // ------------------------------------------------------------------
            // Tier 1 — Module (Class) preconditions
            // ------------------------------------------------------------------
            IEnumerable<PreconditionAttribute> modulePreconditions =
                moduleType.GetCustomAttributes<PreconditionAttribute>(inherit: true);

            PreconditionResult moduleResult =
                await EvaluateGroupedPreconditionsAsync(modulePreconditions, context, services, command)
                      .ConfigureAwait(false);

            if (!moduleResult.IsSuccess)
                return moduleResult;   // Hard stop — do not proceed to method tier.

            // ------------------------------------------------------------------
            // Tier 2 — Method (Command) preconditions
            // ------------------------------------------------------------------
            IEnumerable<PreconditionAttribute> methodPreconditions =
                commandMethod.GetCustomAttributes<PreconditionAttribute>(inherit: true);

            PreconditionResult methodResult =
                await EvaluateGroupedPreconditionsAsync(methodPreconditions, context, services, command)
                      .ConfigureAwait(false);

            if (!methodResult.IsSuccess)
                return methodResult;   // Hard stop — do not proceed to parameter tier.

            // ------------------------------------------------------------------
            // Tier 3 — Parameter preconditions
            // ------------------------------------------------------------------
            foreach (ResolvedParameter resolved in resolvedParameters)
            {
                IEnumerable<ParameterPreconditionAttribute> paramPreconditions =
                    resolved.ParameterInfo.GetCustomAttributes<ParameterPreconditionAttribute>(inherit: true);

                PreconditionResult paramResult =
                    await EvaluateGroupedParameterPreconditionsAsync(
                            paramPreconditions,
                            context,
                            resolved.Value,
                            resolved.ParameterInfo,
                            services,
                            command)
                          .ConfigureAwait(false);

                if (!paramResult.IsSuccess)
                    return paramResult;  // Fail fast on the first failing parameter.
            }

            return PreconditionResult.FromSuccess();
        }

        // =========================================================================
        // Private — Group-Aware Evaluation Helpers
        // =========================================================================

        /// <summary>
        /// Evaluates a collection of <see cref="PreconditionAttribute"/> instances
        /// applying OR logic within groups and AND logic between groups.
        /// </summary>
        /// <param name="preconditions">The attributes to evaluate.</param>
        /// <param name="context">Current command context.</param>
        /// <param name="services">DI service provider.</param>
        /// <param name="command">Command metadata.</param>
        /// <returns>
        /// A passing <see cref="PreconditionResult"/> if every group passes, or the
        /// first failing group result.
        /// </returns>
        private static async Task<PreconditionResult> EvaluateGroupedPreconditionsAsync(
            IEnumerable<PreconditionAttribute> preconditions,
            CommandContext context,
            IServiceProvider services,
            CommandMetadata command)
        {
            // Partition into: named groups (OR within group) and ungrouped (AND individually).
            // Using Dictionary<string, List<...>> to batch named groups for OR evaluation.

            var namedGroups = new Dictionary<string, List<PreconditionAttribute>>(StringComparer.Ordinal);
            var ungrouped = new List<PreconditionAttribute>();

            foreach (PreconditionAttribute attr in preconditions)
            {
                if (string.IsNullOrEmpty(attr.Group))
                {
                    ungrouped.Add(attr);
                }
                else
                {
                    if (!namedGroups.TryGetValue(attr.Group!, out List<PreconditionAttribute>? list))
                    {
                        list = new List<PreconditionAttribute>();
                        namedGroups[attr.Group!] = list;
                    }
                    list.Add(attr);
                }
            }

            // --- Evaluate ungrouped attributes with AND logic ---
            foreach (PreconditionAttribute attr in ungrouped)
            {
                PreconditionResult result =
                    await attr.CheckPermissionsAsync(context, services, command).ConfigureAwait(false);

                if (!result.IsSuccess)
                    return result;  // AND: first failure short-circuits.
            }

            // --- Evaluate each named group with OR logic, then AND the groups together ---
            foreach (KeyValuePair<string, List<PreconditionAttribute>> group in namedGroups)
            {
                PreconditionResult? lastFailure = null;
                bool groupPassed = false;

                foreach (PreconditionAttribute attr in group.Value)
                {
                    PreconditionResult result =
                        await attr.CheckPermissionsAsync(context, services, command).ConfigureAwait(false);

                    if (result.IsSuccess)
                    {
                        groupPassed = true;
                        break;  // OR: first success means the group passes — skip remaining members.
                    }

                    lastFailure = result;
                }

                if (!groupPassed)
                {
                    // Return the last failure from the group as the representative error.
                    return lastFailure
                           ?? PreconditionResult.FromError(
                               $"Precondition group '{group.Key}' failed with no specific error.",
                               PreconditionErrorType.Unknown);
                }
            }

            return PreconditionResult.FromSuccess();
        }

        /// <summary>
        /// Evaluates a collection of <see cref="ParameterPreconditionAttribute"/> instances
        /// applying OR logic within groups and AND logic between groups, analogous to
        /// <see cref="EvaluateGroupedPreconditionsAsync"/> but for parameter-level checks.
        /// </summary>
        /// <param name="preconditions">The parameter precondition attributes to evaluate.</param>
        /// <param name="context">Current command context.</param>
        /// <param name="value">The resolved runtime value for the parameter.</param>
        /// <param name="parameterInfo">Reflected descriptor of the parameter.</param>
        /// <param name="services">DI service provider.</param>
        /// <param name="command">Command metadata.</param>
        /// <returns>
        /// A passing <see cref="PreconditionResult"/> if every group passes, or the
        /// first failing group result.
        /// </returns>
        private static async Task<PreconditionResult> EvaluateGroupedParameterPreconditionsAsync(
            IEnumerable<ParameterPreconditionAttribute> preconditions,
            CommandContext context,
            object? value,
            ParameterInfo parameterInfo,
            IServiceProvider services,
            CommandMetadata command)
        {
            var namedGroups = new Dictionary<string, List<ParameterPreconditionAttribute>>(StringComparer.Ordinal);
            var ungrouped = new List<ParameterPreconditionAttribute>();

            foreach (ParameterPreconditionAttribute attr in preconditions)
            {
                if (string.IsNullOrEmpty(attr.Group))
                {
                    ungrouped.Add(attr);
                }
                else
                {
                    if (!namedGroups.TryGetValue(attr.Group!, out List<ParameterPreconditionAttribute>? list))
                    {
                        list = new List<ParameterPreconditionAttribute>();
                        namedGroups[attr.Group!] = list;
                    }
                    list.Add(attr);
                }
            }

            // --- AND across ungrouped ---
            foreach (ParameterPreconditionAttribute attr in ungrouped)
            {
                PreconditionResult result =
                    await attr.CheckAsync(context, value, parameterInfo, services, command)
                               .ConfigureAwait(false);

                if (!result.IsSuccess)
                    return result;
            }

            // --- AND across groups, OR within each group ---
            foreach (KeyValuePair<string, List<ParameterPreconditionAttribute>> group in namedGroups)
            {
                PreconditionResult? lastFailure = null;
                bool groupPassed = false;

                foreach (ParameterPreconditionAttribute attr in group.Value)
                {
                    PreconditionResult result =
                        await attr.CheckAsync(context, value, parameterInfo, services, command)
                                   .ConfigureAwait(false);

                    if (result.IsSuccess)
                    {
                        groupPassed = true;
                        break;
                    }

                    lastFailure = result;
                }

                if (!groupPassed)
                {
                    return lastFailure
                           ?? PreconditionResult.FromError(
                               $"Parameter precondition group '{group.Key}' on parameter '{parameterInfo.Name}' failed with no specific error.",
                               PreconditionErrorType.Unknown);
                }
            }

            return PreconditionResult.FromSuccess();
        }
    }
}