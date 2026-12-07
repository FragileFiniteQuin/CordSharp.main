// =============================================================================
// CordSharp - A high-performance, zero-allocation .NET 8/9 Discord bot library
// =============================================================================
// File        : PreconditionResult.cs
// Namespace   : CordSharp.Core.Preconditions
// Description : Rich result type for precondition and middleware pipeline
//               evaluations. Replaces primitive bool returns with structured
//               success/failure state including typed error classification.
// Author      : CordSharp Contributors
// License     : MIT
// =============================================================================

using System;

namespace CordSharp.Core.Preconditions
{
    // =========================================================================
    // Error Type Enum
    // =========================================================================

    /// <summary>
    /// Classifies the reason a precondition check failed, enabling callers to
    /// react to specific failure modes without parsing free-form strings.
    /// </summary>
    public enum PreconditionErrorType
    {
        /// <summary>
        /// The error type could not be determined or does not fit another category.
        /// </summary>
        Unknown = 0,

        /// <summary>
        /// The invoking user lacks one or more required Discord permissions.
        /// </summary>
        MissingUserPermission,

        /// <summary>
        /// The bot itself lacks one or more required Discord permissions.
        /// </summary>
        MissingBotPermission,

        /// <summary>
        /// The command is currently rate-limited for the relevant bucket
        /// (user, channel, guild, or global).
        /// </summary>
        Cooldown,

        /// <summary>
        /// A required parameter constraint was violated.
        /// </summary>
        InvalidParameter,

        /// <summary>
        /// The command requires a guild context but was invoked in a DM.
        /// </summary>
        NotInGuild,

        /// <summary>
        /// The command requires a DM context but was invoked in a guild.
        /// </summary>
        NotInDm,

        /// <summary>
        /// A custom precondition defined by a third-party module raised this error.
        /// </summary>
        Custom
    }

    // =========================================================================
    // PreconditionResult
    // =========================================================================

    /// <summary>
    /// Represents the outcome of a precondition or middleware pipeline evaluation.
    /// <para>
    /// Instances are created exclusively through the static factory methods
    /// <see cref="FromSuccess"/> and <see cref="FromError(string, PreconditionErrorType)"/>
    /// to enforce a consistent, immutable result shape across the entire pipeline.
    /// </para>
    /// </summary>
    /// <remarks>
    /// Designed to be allocation-friendly: the singleton <see cref="SuccessResult"/>
    /// is reused for every successful evaluation, avoiding heap pressure on the
    /// hot path of command dispatch.
    /// </remarks>
    public sealed class PreconditionResult
    {
        // -------------------------------------------------------------------------
        // Singleton success instance — reused to avoid per-invocation allocations.
        // -------------------------------------------------------------------------
        private static readonly PreconditionResult SuccessResult =
            new PreconditionResult(isSuccess: true, errorMessage: null, errorReason: PreconditionErrorType.Unknown);

        // -------------------------------------------------------------------------
        // Properties
        // -------------------------------------------------------------------------

        /// <summary>
        /// Gets a value indicating whether all preconditions in the evaluated
        /// scope passed successfully.
        /// </summary>
        public bool IsSuccess { get; }

        /// <summary>
        /// Gets a human-readable description of the failure reason, or
        /// <see langword="null"/> when <see cref="IsSuccess"/> is <see langword="true"/>.
        /// </summary>
        public string? ErrorMessage { get; }

        /// <summary>
        /// Gets the strongly-typed classification of why the precondition failed,
        /// or <see cref="PreconditionErrorType.Unknown"/> when
        /// <see cref="IsSuccess"/> is <see langword="true"/>.
        /// </summary>
        public PreconditionErrorType ErrorReason { get; }

        // -------------------------------------------------------------------------
        // Constructor (private — use factory methods)
        // -------------------------------------------------------------------------

        private PreconditionResult(bool isSuccess, string? errorMessage, PreconditionErrorType errorReason)
        {
            IsSuccess = isSuccess;
            ErrorMessage = errorMessage;
            ErrorReason = errorReason;
        }

        // -------------------------------------------------------------------------
        // Factory Methods
        // -------------------------------------------------------------------------

        /// <summary>
        /// Returns a shared, allocation-free <see cref="PreconditionResult"/> that
        /// signals a successful precondition evaluation.
        /// </summary>
        /// <returns>The singleton success result.</returns>
        public static PreconditionResult FromSuccess()
            => SuccessResult;

        /// <summary>
        /// Creates a new <see cref="PreconditionResult"/> that signals a failed
        /// precondition evaluation with a descriptive message and typed reason.
        /// </summary>
        /// <param name="reason">
        /// A human-readable explanation of why the check failed. This text is
        /// typically surfaced to the command invoker or logged by the host.
        /// </param>
        /// <param name="type">
        /// The <see cref="PreconditionErrorType"/> that categorises the failure,
        /// enabling callers to branch on the error kind without string parsing.
        /// </param>
        /// <returns>A new error <see cref="PreconditionResult"/> instance.</returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="reason"/> is <see langword="null"/> or empty.
        /// </exception>
        public static PreconditionResult FromError(string reason, PreconditionErrorType type = PreconditionErrorType.Unknown)
        {
            if (string.IsNullOrEmpty(reason))
                throw new ArgumentNullException(nameof(reason), "Error reason must not be null or empty.");

            return new PreconditionResult(isSuccess: false, errorMessage: reason, errorReason: type);
        }

        /// <summary>
        /// Creates a new error <see cref="PreconditionResult"/> by forwarding the
        /// <see cref="ErrorMessage"/> and <see cref="ErrorReason"/> of an existing
        /// failed result. Useful when wrapping or re-throwing inner pipeline errors.
        /// </summary>
        /// <param name="inner">The failed result to propagate.</param>
        /// <returns>A new error result with the same message and reason.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="inner"/> is a success result.
        /// </exception>
        public static PreconditionResult FromError(PreconditionResult inner)
        {
            if (inner.IsSuccess)
                throw new ArgumentException("Cannot create an error result from a successful result.", nameof(inner));

            return new PreconditionResult(false, inner.ErrorMessage, inner.ErrorReason);
        }

        // -------------------------------------------------------------------------
        // Overrides
        // -------------------------------------------------------------------------

        /// <inheritdoc/>
        public override string ToString()
            => IsSuccess
                ? "PreconditionResult { IsSuccess = true }"
                : $"PreconditionResult {{ IsSuccess = false, ErrorReason = {ErrorReason}, ErrorMessage = \"{ErrorMessage}\" }}";
    }
}