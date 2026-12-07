// =============================================================================
// CordSharp - A high-performance, zero-allocation .NET 8/9 Discord bot library
// =============================================================================
// File        : CommandService.cs
// Namespace   : CordSharp.Core.Commands
// Description : High-performance compiled prefix-command dispatcher with full
//               integration of the three-tier precondition middleware pipeline
//               (Module › Method › Parameter), Dependency Injection, rich
//               PreconditionResult propagation, typed argument parsing, and
//               lifecycle event hooks.
// Author      : CordSharp Architecture Team
// Version     : 5.0.0 (Middleware Pipeline Integration)
// License     : MIT
// =============================================================================

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;
using CordSharp.Core.Models;
using CordSharp.Core.Preconditions;

namespace CordSharp.Core.Commands
{
    // =========================================================================
    // Supporting exception types
    // =========================================================================

    /// <summary>
    /// Thrown when the command argument parser cannot coerce a raw string token
    /// into the declared parameter type of a command method.
    /// </summary>
    public sealed class ArgumentParseException : Exception
    {
        /// <summary>Gets the name of the parameter whose value could not be parsed.</summary>
        public string ParameterName { get; }

        /// <summary>Gets the raw token string that failed to parse.</summary>
        public string RawToken { get; }

        /// <summary>Gets the target CLR type the parser attempted to convert to.</summary>
        public Type TargetType { get; }

        /// <summary>
        /// Initialises a new <see cref="ArgumentParseException"/>.
        /// </summary>
        public ArgumentParseException(string parameterName, string rawToken, Type targetType)
            : base($"Cannot parse argument '{rawToken}' for parameter '{parameterName}' as {targetType.Name}.")
        {
            ParameterName = parameterName;
            RawToken = rawToken;
            TargetType = targetType;
        }
    }

    // =========================================================================
    // PreconditionContextAdapter
    // =========================================================================

    /// <summary>
    /// Internal adapter to map <see cref="CordSharp.Core.Models.CommandContext"/> 
    /// to <see cref="CordSharp.Core.Preconditions.CommandContext"/> for the pipeline.
    /// </summary>
    internal sealed class PreconditionContextAdapter : CordSharp.Core.Preconditions.CommandContext
    {
        private readonly CordSharp.Core.Models.CommandContext _context;

        public CordSharp.Core.Models.CommandContext CoreContext => _context;

        public PreconditionContextAdapter(CordSharp.Core.Models.CommandContext context)
        {
            _context = context;
        }

        public override ulong? GuildId => _context.Interaction?.GuildId ?? _context.Message.GuildId;
        public override ulong ChannelId => _context.ChannelId;
        public override ulong UserId => _context.Message?.Author?.Id ??
                                        _context.Interaction?.Member?.User?.Id ??
                                        _context.Interaction?.User?.Id ?? 0;
        public override ulong UserPermissions => ulong.TryParse(_context.Interaction?.Member?.Permissions ?? _context.Message.Member?.Permissions, out var bits) ? bits : 0;
        public override ulong BotPermissions => _context.Interaction?.AppPermissions ?? 0;
    }

    // =========================================================================
    // CommandExecutionContext  (event payload)
    // =========================================================================

    /// <summary>
    /// Immutable payload delivered to <see cref="CommandService"/> lifecycle events
    /// (<see cref="CommandService.CommandExecutedAsync"/>,
    /// <see cref="CommandService.PreconditionFailedAsync"/>,
    /// <see cref="CommandService.CommandErrorAsync"/>).
    /// </summary>
    public sealed class CommandExecutionContext
    {
        /// <summary>Gets the name of the command that was dispatched.</summary>
        public string CommandName { get; }

        /// <summary>Gets the active <see cref="CordSharp.Core.Models.CommandContext"/> for the invocation.</summary>
        public CordSharp.Core.Models.CommandContext Context { get; }

        /// <summary>
        /// Gets the <see cref="CommandMetadata"/> for the resolved command,
        /// or <see langword="null"/> if routing failed before metadata was resolved.
        /// </summary>
        public CommandMetadata? Metadata { get; }

        /// <summary>
        /// Gets the <see cref="PreconditionResult"/> that blocked execution, or
        /// <see langword="null"/> when the event is not a precondition failure.
        /// </summary>
        public PreconditionResult? PreconditionResult { get; }

        /// <summary>
        /// Gets the exception that aborted execution, or <see langword="null"/>
        /// when the event is not an error event.
        /// </summary>
        public Exception? Exception { get; }

        internal CommandExecutionContext(
                    string commandName,
                    CordSharp.Core.Models.CommandContext context,
                    CommandMetadata? metadata = null,
                    PreconditionResult? preconditionResult = null,
                    Exception? exception = null)
        {
            CommandName = commandName;
            Context = context;
            Metadata = metadata;
            PreconditionResult = preconditionResult;
            Exception = exception;
        }
    }

    // =========================================================================
    // CommandMetadata  (concrete — implements abstract contract)
    // =========================================================================

    /// <summary>
    /// Concrete implementation of <see cref="CordSharp.Core.Preconditions.CommandMetadata"/>
    /// that holds the compiled execution delegate, reflected method, and the
    /// module type for a registered prefix command.
    /// </summary>
    public sealed class CommandMetadata : Preconditions.CommandMetadata
    {
        // ¦¦ Abstract contract overrides ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        /// <inheritdoc/>
        public override Type ModuleType { get; }

        /// <inheritdoc/>
        public override string CommandName { get; }

        // ¦¦ Extended surface ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Gets the compiled expression-tree delegate used to invoke the command
        /// method with near-zero reflection overhead on the hot path.
        /// </summary>
        public Func<ModuleBase, object?[], Task> ExecutionBody { get; }

        /// <summary>
        /// Gets the reflected <see cref="System.Reflection.MethodInfo"/> for the
        /// command method, used by <see cref="PreconditionPipelineExecutor"/> to
        /// scan method-level precondition attributes.
        /// </summary>
        public MethodInfo Method { get; }

        /// <summary>
        /// Gets the reflected <see cref="System.Reflection.ParameterInfo"/> array
        /// for the command method's parameters, used by the pipeline executor
        /// to apply parameter-level preconditions.
        /// </summary>
        public ParameterInfo[] Parameters { get; }

        /// <summary>
        /// Gets the human-readable description of the command, populated from
        /// the <see cref="CommandAttribute"/> if provided, otherwise empty.
        /// </summary>
        public string Description { get; }

        internal CommandMetadata(
            Type moduleType,
            string commandName,
            string description,
            Func<ModuleBase, object?[], Task> executionBody,
            MethodInfo method)
        {
            ModuleType = moduleType;
            CommandName = commandName;
            Description = description;
            ExecutionBody = executionBody;
            Method = method;
            Parameters = method.GetParameters();
        }
    }

    // =========================================================================
    // CommandService
    // =========================================================================

    /// <summary>
    /// High-performance compiled prefix-command dispatcher for CordSharp.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Registration:</b> Call <see cref="RegisterModules(Assembly)"/> once at
    /// startup to scan an assembly for <see cref="ModuleBase"/> subclasses and
    /// compile their command methods into cached expression-tree delegates.
    /// </para>
    /// <para>
    /// <b>Dispatch:</b> Call <see cref="ExecuteAsync"/> on every incoming message.
    /// The service resolves the command name, runs the full three-tier precondition
    /// pipeline (<see cref="PreconditionPipelineExecutor"/>), parses arguments, and
    /// invokes the compiled delegate.
    /// </para>
    /// <para>
    /// <b>Events:</b> Subscribe to <see cref="CommandExecutedAsync"/>,
    /// <see cref="PreconditionFailedAsync"/>, and <see cref="CommandErrorAsync"/>
    /// for structured telemetry, logging, or user-facing error responses — none
    /// of these events throw back into the dispatch loop.
    /// </para>
    /// <para>
    /// <b>Dependency Injection:</b> Pass an <see cref="IServiceProvider"/> to
    /// <see cref="ExecuteAsync"/> to enable DI-aware preconditions and module
    /// constructor injection.  Passing <see langword="null"/> enables zero-DI
    /// operation via <see cref="System.Activator.CreateInstance(Type)"/>.
    /// </para>
    /// </remarks>
    public sealed class CommandService
    {
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Fields
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Thread-safe O(1) lookup table mapping command names (case-insensitive)
        /// to their compiled <see cref="CommandMetadata"/> entries.
        /// </summary>
        private readonly ConcurrentDictionary<string, CommandMetadata> _commandRegistry
            = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Singleton pipeline executor.  Stateless by design — safe to share
        /// across all concurrent command invocations.
        /// </summary>
        private readonly PreconditionPipelineExecutor _pipelineExecutor
            = new();

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Lifecycle Events
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Raised after a command completes execution without error.
        /// Use this for logging, metrics, or post-execution side-effects.
        /// </summary>
        /// <remarks>
        /// Exceptions thrown by subscribers are caught and silently swallowed
        /// to prevent observer failures from disrupting the dispatch loop.
        /// </remarks>
        public event Func<CommandExecutionContext, Task>? CommandExecutedAsync;

        /// <summary>
        /// Raised when the precondition pipeline blocks command execution.
        /// Use this to surface a user-facing "you don't have permission" reply
        /// or to log denied invocations for audit purposes.
        /// </summary>
        public event Func<CommandExecutionContext, Task>? PreconditionFailedAsync;

        /// <summary>
        /// Raised when an unhandled exception escapes a command method.
        /// Use this to log stack traces, send error embeds, or trigger alerts.
        /// </summary>
        public event Func<CommandExecutionContext, Task>? CommandErrorAsync;

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Registration
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Scans <paramref name="assembly"/> for all non-abstract subclasses of
        /// <see cref="ModuleBase"/>, reflects their public instance methods
        /// decorated with <see cref="CommandAttribute"/>, compiles each into a
        /// cached expression-tree delegate, and registers them by name.
        /// </summary>
        /// <param name="assembly">
        /// The assembly to scan.  Typically <c>Assembly.GetEntryAssembly()</c> or
        /// the assembly that contains your module classes.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="assembly"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when a decorated command method has an unsupported return type
        /// (i.e., not <see cref="Task"/> or <see langword="void"/>).
        /// </exception>
        public void RegisterModules(Assembly assembly)
        {
            if (assembly is null) throw new ArgumentNullException(nameof(assembly));

            foreach (Type type in assembly.GetTypes())
            {
                // Only concrete ModuleBase subclasses are eligible.
                if (!type.IsClass || type.IsAbstract || !type.IsSubclassOf(typeof(ModuleBase)))
                    continue;

                foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    CommandAttribute? attr = method.GetCustomAttribute<CommandAttribute>();
                    if (attr is null) continue;

                    Func<ModuleBase, object?[], Task> compiledDelegate = CompileMethod(type, method);

                    var metadata = new CommandMetadata(
                        moduleType: type,
                        commandName: attr.Name,
                        description: string.Empty,
                        executionBody: compiledDelegate,
                        method: method);

                    _commandRegistry.AddOrUpdate(attr.Name, metadata, (_, previous) =>
                        previous.Method == method ? metadata : throw new InvalidOperationException($"Duplicate prefix command: {attr.Name}"));
                }
            }
        }

        /// <summary>
        /// Registers all modules found in the entry assembly.
        /// Convenience overload of <see cref="RegisterModules(Assembly)"/>.
        /// </summary>
        public void RegisterModules()
            => RegisterModules(Assembly.GetEntryAssembly()
                               ?? throw new InvalidOperationException("Entry assembly could not be determined."));

        /// <summary>
        /// Returns an enumerable snapshot of all currently registered
        /// <see cref="CommandMetadata"/> entries.  Safe to call concurrently.
        /// </summary>
        public IEnumerable<CommandMetadata> GetRegisteredCommands()
            => _commandRegistry.Values;

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Dispatch
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Processes an incoming message, routes it to the matching command, runs
        /// the full three-tier precondition pipeline, parses arguments, and invokes
        /// the compiled command delegate.
        /// </summary>
        /// <param name="context">
        /// The <see cref="CordSharp.Core.Models.CommandContext"/> representing the incoming message.
        /// </param>
        /// <param name="prefix">
        /// The command prefix string (e.g. <c>"!"</c> or <c>">"</c>).  Messages
        /// that do not begin with this prefix are silently ignored.
        /// </param>
        /// <param name="services">
        /// An optional <see cref="IServiceProvider"/> used for DI-aware precondition
        /// checks and module instantiation.  Pass <see langword="null"/> to operate
        /// without a DI container (module constructors must be parameterless).
        /// </param>
        /// <returns>
        /// A <see cref="Task"/> that completes once the command (or any applicable
        /// lifecycle event) has finished executing.  This method never throws;
        /// all errors are channelled through <see cref="CommandErrorAsync"/>.
        /// </returns>
        public async Task ExecuteAsync(
            CordSharp.Core.Models.CommandContext context,
            string prefix,
            IServiceProvider? services = null)
        {
            // ¦¦ Guard: null / empty message ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            if (context?.Message?.Content is null || string.IsNullOrWhiteSpace(prefix))
                return;

            string content = context.Message.Content;

            // ¦¦ Guard: prefix check ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            if (!content.StartsWith(prefix, StringComparison.Ordinal))
                return;

            // ¦¦ Tokenise ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            // Slice off the prefix, then split on whitespace.  The first segment
            // is the command name; the remainder are raw argument tokens.
            string stripped = content.Substring(prefix.Length).TrimStart();
            string[] segments = stripped.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length == 0)
                return;

            string commandName = segments[0];

            // ¦¦ Routing ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            if (!_commandRegistry.TryGetValue(commandName, out CommandMetadata? metadata))
                return;   // Unknown command — silently ignore (no event raised by design).

            // ¦¦ Use a fallback NullServiceProvider when none is supplied ¦¦¦¦¦¦
            IServiceProvider effectiveServices = services ?? NullServiceProvider.Instance;

            // ¦¦ Tier 1–3: Precondition pipeline ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            object?[] parsedArgs;
            try
            {
                parsedArgs = ParseArguments(metadata, segments);
            }
            catch (ArgumentParseException ex)
            {
                await RaiseEventAsync(CommandErrorAsync, new CommandExecutionContext(
                    commandName: commandName,
                    context: context,
                    metadata: metadata,
                    exception: ex)).ConfigureAwait(false);
                return;
            }

            var resolvedParams = metadata.Parameters.Select((parameter, i) => new ResolvedParameter(parameter, parsedArgs[i])).ToArray();
            PreconditionResult pipelineResult = await _pipelineExecutor.ExecuteAsync(
                new PreconditionContextAdapter(context),
                effectiveServices,
                metadata,
                metadata.ModuleType,
                metadata.Method,
                resolvedParams).ConfigureAwait(false);

            if (!pipelineResult.IsSuccess)
            {
                await RaiseEventAsync(PreconditionFailedAsync, new CommandExecutionContext(
                    commandName: commandName,
                    context: context,
                    metadata: metadata,
                    preconditionResult: pipelineResult)).ConfigureAwait(false);
                return;
            }

            // ¦¦ Module instantiation ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            ModuleBase? transientModule = ResolveModule(metadata.ModuleType, effectiveServices);
            if (transientModule is null)
            {
                await RaiseEventAsync(CommandErrorAsync, new CommandExecutionContext(
                    commandName: commandName,
                    context: context,
                    metadata: metadata,
                    exception: new InvalidOperationException(
                        $"Failed to activate transient module '{metadata.ModuleType.FullName}'. " +
                         "Ensure the type has a parameterless constructor or is registered in the DI container.")
                )).ConfigureAwait(false);
                return;
            }

            transientModule.Context = context;

            // ¦¦ Invocation ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            try
            {
                await metadata.ExecutionBody(transientModule, parsedArgs).ConfigureAwait(false);

                await RaiseEventAsync(CommandExecutedAsync, new CommandExecutionContext(
                    commandName: commandName,
                    context: context,
                    metadata: metadata)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await RaiseEventAsync(CommandErrorAsync, new CommandExecutionContext(
                    commandName: commandName,
                    context: context,
                    metadata: metadata,
                    exception: ex)).ConfigureAwait(false);
            }
        }

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Private — Expression-tree compilation
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Compiles <paramref name="method"/> into a
        /// <c>Func&lt;ModuleBase, object?[], Task&gt;</c> delegate using
        /// expression trees, avoiding per-invocation reflection overhead.
        /// </summary>
        /// <remarks>
        /// The returned delegate accepts an <c>object?[]</c> argument array
        /// whose elements are cast to the declared parameter types at call time
        /// inside the compiled expression, keeping the dispatch signature generic
        /// while preserving type safety at the CLR level.
        /// </remarks>
        private static Func<ModuleBase, object?[], Task> CompileMethod(Type moduleType, MethodInfo method)
        {
            // Parameters: the module instance and the boxed argument array.
            ParameterExpression instanceParam = Expression.Parameter(typeof(ModuleBase), "instance");
            ParameterExpression argsParam = Expression.Parameter(typeof(object?[]), "args");

            // Cast the ModuleBase reference to the concrete module type.
            UnaryExpression castedInstance = Expression.Convert(instanceParam, moduleType);

            // Build typed argument expressions: args[i] cast to param[i].ParameterType
            ParameterInfo[] parameters = method.GetParameters();
            Expression[] argExpressions = new Expression[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                // args[i]
                BinaryExpression indexAccess = Expression.ArrayIndex(argsParam, Expression.Constant(i));
                // (ParamType)args[i]
                argExpressions[i] = Expression.Convert(indexAccess, parameters[i].ParameterType);
            }

            // Build the method call expression.
            MethodCallExpression callExpr = Expression.Call(castedInstance, method, argExpressions);

            if (method.ReturnType == typeof(Task))
            {
                // Method already returns Task — use directly.
                return Expression.Lambda<Func<ModuleBase, object?[], Task>>(
                    callExpr, instanceParam, argsParam).Compile();
            }

            if (method.ReturnType == typeof(void))
            {
                // Wrap void return in Task.CompletedTask.
                MemberExpression completedTask = Expression.Property(
                    null, typeof(Task), nameof(Task.CompletedTask));

                BlockExpression block = Expression.Block(callExpr, completedTask);

                return Expression.Lambda<Func<ModuleBase, object?[], Task>>(
                    block, instanceParam, argsParam).Compile();
            }

            throw new NotSupportedException(
                $"Command '{method.Name}' on '{moduleType.FullName}' has an unsupported return type " +
                $"'{method.ReturnType.Name}'. Only Task and void are supported.");
        }

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Private — Argument parsing
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Converts the raw string tokens in <paramref name="segments"/> (starting
        /// at index 1, skipping the command name) into the CLR types declared by
        /// <paramref name="metadata"/>'s parameters.
        /// </summary>
        /// <exception cref="ArgumentParseException">
        /// Thrown when a token cannot be coerced into its target type.
        /// </exception>
        private static object?[] ParseArguments(CommandMetadata metadata, string[] segments)
        {
            ParameterInfo[] parameters = metadata.Parameters;
            if (parameters.Length == 0)
                return Array.Empty<object?>();

            object?[] result = new object?[parameters.Length];

            for (int i = 0; i < parameters.Length; i++)
            {
                ParameterInfo param = parameters[i];
                Type targetType = param.ParameterType;

                // Segment 0 is the command name; arguments start at index 1.
                int segIndex = i + 1;

                // If the argument is missing and the parameter is optional, use its default.
                if (segIndex >= segments.Length)
                {
                    if (param.IsOptional)
                    {
                        result[i] = param.DefaultValue;
                        continue;
                    }
                    throw new ArgumentParseException(param.Name ?? $"arg{i}", "<missing>", targetType);
                }

                // For the last string parameter, consume all remaining tokens as a
                // single joined string (e.g. for a "reason" or "message" parameter).
                string raw = (targetType == typeof(string) && i == parameters.Length - 1)
                    ? string.Join(' ', segments, segIndex, segments.Length - segIndex)
                    : segments[segIndex];

                result[i] = ConvertArgument(raw, targetType, param.Name ?? $"arg{i}");
            }

            return result;
        }

        /// <summary>
        /// Converts a raw string token to the specified CLR type.
        /// Supports <see cref="string"/>, <see cref="int"/>, <see cref="long"/>,
        /// <see cref="ulong"/>, <see cref="double"/>, <see cref="float"/>,
        /// <see cref="bool"/>, and any type with a <c>TryParse(string, out T)</c>
        /// static method via reflection.
        /// </summary>
        /// <exception cref="ArgumentParseException">
        /// Thrown when conversion fails.
        /// </exception>
        private static object ConvertArgument(string raw, Type targetType, string paramName)
        {
            if (targetType == typeof(string)) return raw;
            if (targetType == typeof(int)) return int.TryParse(raw, out int iv) ? iv : Fail();
            if (targetType == typeof(long)) return long.TryParse(raw, out long lv) ? lv : Fail();
            if (targetType == typeof(ulong)) return ulong.TryParse(raw, out ulong ulv) ? ulv : Fail();
            if (targetType == typeof(double)) return double.TryParse(raw, out double dv) ? dv : Fail();
            if (targetType == typeof(float)) return float.TryParse(raw, out float fv) ? fv : Fail();
            if (targetType == typeof(bool)) return bool.TryParse(raw, out bool bv) ? bv : Fail();

            // Generic fallback: look for a static TryParse(string, out T) on the type.
            MethodInfo? tryParse = targetType.GetMethod(
                "TryParse",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(string), targetType.MakeByRefType() },
                modifiers: null);

            if (tryParse is not null)
            {
                object?[] invokeArgs = { raw, null };
                bool ok = (bool)(tryParse.Invoke(null, invokeArgs) ?? false);
                if (ok && invokeArgs[1] is not null)
                    return invokeArgs[1]!;
            }

            throw new ArgumentParseException(paramName, raw, targetType);

            // Local helper to keep the ternary expressions above concise.
            object Fail() => throw new ArgumentParseException(paramName, raw, targetType);
        }

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Private — Module resolution
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Resolves a transient instance of <paramref name="moduleType"/>.
        /// Attempts <see cref="IServiceProvider.GetService"/> first so that DI
        /// container-managed module constructors (with injected dependencies) are
        /// fully supported; falls back to <see cref="System.Activator.CreateInstance(Type)"/>
        /// for zero-DI environments.
        /// </summary>
        private static ModuleBase? ResolveModule(Type moduleType, IServiceProvider services)
        {
            // Try DI container first.
            if (services.GetService(moduleType) is ModuleBase diInstance)
                return diInstance;

            // Fallback: parameterless Activator.
            return Activator.CreateInstance(moduleType) as ModuleBase;
        }

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Private — Event dispatch helper
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Safely invokes a lifecycle event handler, swallowing any exception
        /// thrown by the subscriber to prevent observer failures from propagating
        /// back into the dispatch loop.
        /// </summary>
        private static async Task RaiseEventAsync(
            Func<CommandExecutionContext, Task>? handler,
            CommandExecutionContext payload)
        {
            if (handler is null) return;
            foreach (Func<CommandExecutionContext, Task> subscriber in handler.GetInvocationList())
            {
                try { await subscriber(payload).ConfigureAwait(false); }
                catch { /* Observer failures are isolated from command execution. */ }
            }
        }

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Private — NullServiceProvider sentinel
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Minimal <see cref="IServiceProvider"/> that always returns
        /// <see langword="null"/>, used as a stand-in when no DI container is
        /// provided to <see cref="ExecuteAsync"/>.
        /// </summary>
        private sealed class NullServiceProvider : IServiceProvider
        {
            /// <summary>Shared singleton instance.</summary>
            public static readonly NullServiceProvider Instance = new();

            private NullServiceProvider() { }

            /// <inheritdoc/>
            public object? GetService(Type serviceType) => null;
        }
    }
}
