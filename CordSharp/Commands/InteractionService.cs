// =============================================================================
// CordSharp - A high-performance, zero-allocation .NET 8/9 Discord bot library
// =============================================================================
// File        : InteractionService.cs
// Namespace   : CordSharp.Core.Gateway
// Description : Ultra high-performance application command and component
//               interaction dispatcher with full integration of the three-tier
//               precondition middleware pipeline, Dependency Injection,
//               rich PreconditionResult propagation, wildcard custom-ID routing,
//               lifecycle event hooks, and compiled-delegate invocation.
// Author      : CordSharp Architecture Team
// Version     : 2.0.0 (Middleware Pipeline Integration)
// License     : MIT
// =============================================================================

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;
using CordSharp.Core.Commands;
using CordSharp.Core.Models;
using CordSharp.Core.Preconditions;

namespace CordSharp.Core.Gateway
{
    // =========================================================================
    // ComponentInteractionAttribute
    // =========================================================================

    /// <summary>
    /// Marks a method as the handler for a Discord UI component interaction
    /// (Button, Select Menu, or Modal Submit) identified by its custom ID.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Append <c>*</c> to <c>customId</c> to enable wildcard routing:
    /// the pattern <c>"confirm_delete_*"</c> will match any incoming custom ID
    /// whose prefix is <c>"confirm_delete_"</c>.  This is useful for dynamically
    /// generated IDs that embed entity IDs or nonces.
    /// </para>
    /// <para>
    /// When multiple wildcards could match an incoming ID, the longest matching
    /// pattern wins (most-specific first).
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// // Exact match:
    /// [ComponentInteraction("confirm_ban")]
    /// public async Task ConfirmBanAsync() { ... }
    ///
    /// // Wildcard match — handles "delete_42", "delete_99", etc.:
    /// [ComponentInteraction("delete_*")]
    /// public async Task DeleteEntityAsync() { ... }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class ComponentInteractionAttribute : Attribute
    {
        /// <summary>
        /// Gets the custom ID pattern that this handler is registered for.
        /// A trailing <c>*</c> enables wildcard prefix matching.
        /// </summary>
        public string CustomId { get; }

        /// <summary>
        /// Gets a value indicating whether this registration uses wildcard
        /// prefix matching (i.e., the <see cref="CustomId"/> ends with <c>*</c>).
        /// </summary>
        public bool IsWildcard => CustomId.EndsWith('*');

        /// <summary>
        /// Initialises a new <see cref="ComponentInteractionAttribute"/> with the
        /// specified custom ID pattern.
        /// </summary>
        /// <param name="customId">
        /// The exact custom ID string, or a prefix ending with <c>*</c> for
        /// wildcard routing.
        /// </param>
        /// <exception cref="ArgumentException">
        /// Thrown when <c>customId</c> is null or whitespace.
        /// </exception>
        public ComponentInteractionAttribute(string customId)
        {
            if (string.IsNullOrWhiteSpace(customId))
                throw new ArgumentException("customId must not be null or whitespace.", nameof(customId));

            CustomId = customId;
        }
    }

    // =========================================================================
    // InteractionMetadata  (public — implements abstract contract)
    // =========================================================================

    /// <summary>
    /// Holds compiled invocation metadata for a registered interaction handler,
    /// implementing the <see cref="Preconditions.CommandMetadata"/> contract so
    /// it can be passed directly to <see cref="PreconditionPipelineExecutor"/>.
    /// </summary>
    public sealed class InteractionMetadata : Preconditions.CommandMetadata
    {
        // ¦¦ Abstract contract overrides ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        /// <inheritdoc/>
        public override Type ModuleType { get; }

        /// <inheritdoc/>
        public override string CommandName { get; }

        // ¦¦ Extended surface ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Gets the reflected <see cref="System.Reflection.MethodInfo"/> for this
        /// interaction handler, used by the pipeline executor for attribute scanning.
        /// </summary>
        public MethodInfo Method { get; }

        /// <summary>
        /// Gets the reflected parameters of the handler method, used by the
        /// pipeline executor to apply parameter-level preconditions.
        /// </summary>
        public ParameterInfo[] Parameters { get; }

        /// <summary>
        /// Gets the precompiled expression-tree delegate that invokes the handler
        /// with near-zero reflection overhead.
        /// </summary>
        public Func<ModuleBase, Task> ExecutionBody { get; }
        internal Func<ModuleBase, object?[], Task> Invoke { get; }

        /// <summary>
        /// Gets a value indicating whether this registration uses wildcard
        /// custom-ID matching.
        /// </summary>
        public bool IsWildcard { get; }

        internal InteractionMetadata(
            MethodInfo method,
            Type moduleType,
            string commandName,
            Func<ModuleBase, object?[], Task> executionBody,
            bool isWildcard)
        {
            Method = method;
            ModuleType = moduleType;
            CommandName = commandName;
            Invoke = executionBody;
            Parameters = method.GetParameters();
            ExecutionBody = module =>
            {
                if (Parameters.Length == 0) return executionBody(module, Array.Empty<object?>());
                var data = module.Context.Interaction?.Data ?? throw new InvalidOperationException("Interaction data required.");
                var options = data.Options?.FirstOrDefault() is { Type: 1 } subcommand ? subcommand.Options : data.Options;
                return executionBody(module, SlashParameters.Bind(Parameters, data, options));
            };
            IsWildcard = isWildcard;
        }
    }

    // =========================================================================
    // InteractionExecutionContext  (event payload)
    // =========================================================================

    /// <summary>
    /// Immutable payload delivered to <see cref="InteractionService"/> lifecycle
    /// events (<see cref="InteractionService.InteractionExecutedAsync"/>,
    /// <see cref="InteractionService.PreconditionFailedAsync"/>,
    /// <see cref="InteractionService.InteractionErrorAsync"/>).
    /// </summary>
    public sealed class InteractionExecutionContext
    {
        /// <summary>Gets the identifier (custom ID or slash command name) that was dispatched.</summary>
        public string Identifier { get; }

        /// <summary>Gets the Discord interaction type (2 = slash, 3 = component, 5 = modal).</summary>
        public int InteractionType { get; }

        /// <summary>Gets the active <see cref="CordSharp.Core.Models.CommandContext"/> for the invocation.</summary>
        public CordSharp.Core.Models.CommandContext Context { get; }

        /// <summary>
        /// Gets the <see cref="InteractionMetadata"/> for the resolved handler,
        /// or <see langword="null"/> if routing failed before metadata was resolved.
        /// </summary>
        public InteractionMetadata? Metadata { get; }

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

        internal InteractionExecutionContext(
                    string identifier,
                    int interactionType,
                    CordSharp.Core.Models.CommandContext context,
                    InteractionMetadata? metadata = null,
                    PreconditionResult? preconditionResult = null,
                    Exception? exception = null)
        {
            Identifier = identifier;
            InteractionType = interactionType;
            Context = context;
            Metadata = metadata;
            PreconditionResult = preconditionResult;
            Exception = exception;
        }
    }

    // =========================================================================
    // InteractionService
    // =========================================================================

    /// <summary>
    /// Ultra high-performance thread-safe router for Discord application commands
    /// and UI component interactions with full middleware pipeline support.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Dual-channel dispatch:</b> slash commands and components/modals are
    /// stored in isolated <see cref="ConcurrentDictionary{TKey,TValue}"/> registries.
    /// Slash commands use <see cref="StringComparer.OrdinalIgnoreCase"/> (as per the
    /// Discord API spec); component custom IDs use
    /// <see cref="StringComparer.Ordinal"/> (exact, case-sensitive matching).
    /// </para>
    /// <para>
    /// <b>Wildcard routing:</b> Component handlers registered with a custom ID
    /// ending in <c>*</c> match any incoming ID that begins with the declared
    /// prefix. The longest matching prefix wins to support hierarchical ID schemes.
    /// </para>
    /// <para>
    /// <b>Pipeline:</b> Every resolved handler runs through the three-tier
    /// <see cref="PreconditionPipelineExecutor"/> (Module › Method › Parameter)
    /// before invocation, enforcing OR/AND group logic and DI-injected checks.
    /// </para>
    /// <para>
    /// <b>Events:</b> Subscribe to <see cref="InteractionExecutedAsync"/>,
    /// <see cref="PreconditionFailedAsync"/>, and <see cref="InteractionErrorAsync"/>
    /// for logging, metrics, or user-facing error embeds.
    /// </para>
    /// </remarks>
    public sealed class InteractionService
    {
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Registries
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Channel 1 — UI Components (interaction types 3 and 5).
        /// Keys are exact custom IDs or wildcard prefixes (without the trailing '*').
        /// Ordinal comparison preserves Discord's case-sensitive custom-ID semantics.
        /// </summary>
        private readonly ConcurrentDictionary<string, InteractionMetadata> _componentRegistry
            = new(StringComparer.Ordinal);

        /// <summary>
        /// Channel 2 — Slash Commands (interaction type 2).
        /// OrdinalIgnoreCase per the Discord API specification.
        /// </summary>
        private readonly ConcurrentDictionary<string, InteractionMetadata> _slashRegistry
            = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Ordered list of wildcard prefixes (descending length) used for
        /// O(n) longest-prefix matching on component custom IDs.
        /// Maintained alongside <see cref="_componentRegistry"/>.
        /// </summary>
        private readonly ConcurrentDictionary<(int Type, string Name), InteractionMetadata> _contextMenus = new();

        private readonly List<string> _wildcardPrefixes = new();

        /// <summary>Lock object guarding mutations to <see cref="_wildcardPrefixes"/>.</summary>
        private readonly object _wildcardLock = new();

        /// <summary>Singleton stateless pipeline executor.</summary>
        private readonly PreconditionPipelineExecutor _pipelineExecutor = new();

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Lifecycle Events
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Raised after an interaction handler completes successfully.
        /// Use for logging, metrics, or audit trails.
        /// </summary>
        public event Func<InteractionExecutionContext, Task>? InteractionExecutedAsync;

        public Func<CordSharp.Core.Models.CommandContext, string, InteractionOption, Task<IReadOnlyList<CommandChoice>>>? AutocompleteAsync { get; set; }

        /// <summary>
        /// Raised when the precondition pipeline blocks handler execution.
        /// Use to send a user-facing "permission denied" response.
        /// </summary>
        public event Func<InteractionExecutionContext, Task>? PreconditionFailedAsync;

        /// <summary>
        /// Raised when an unhandled exception escapes an interaction handler.
        /// Use to log the error and optionally send an ephemeral error response.
        /// </summary>
        public event Func<InteractionExecutionContext, Task>? InteractionErrorAsync;

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Registration
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Scans <paramref name="assembly"/> for all non-abstract subclasses of
        /// <see cref="ModuleBase"/>, reflects their public instance methods
        /// decorated with <see cref="SlashCommandAttribute"/> or
        /// <see cref="ComponentInteractionAttribute"/>, compiles each into a
        /// cached expression-tree delegate, and registers them into the
        /// appropriate routing channel.
        /// </summary>
        /// <param name="assembly">
        /// The assembly to scan.  Typically the entry assembly or the one that
        /// contains your interaction module classes.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="assembly"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when a decorated handler method does not return <see cref="Task"/>.
        /// </exception>
        public void RegisterInteractions(Assembly assembly)
        {
            if (assembly is null) throw new ArgumentNullException(nameof(assembly));

            IEnumerable<Type> moduleTypes = assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsSubclassOf(typeof(ModuleBase)));

            foreach (Type type in moduleTypes) RegisterModule(type);
        }

        public void RegisterModule<T>() where T : ModuleBase => RegisterModule(typeof(T));

        private void RegisterModule(Type type)
        {
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                // ¦¦ Validate return type ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
                bool hasSlash = method.GetCustomAttribute<SlashCommandAttribute>() is not null;
                bool hasComponent = method.GetCustomAttribute<ComponentInteractionAttribute>() is not null;

                var menu = method.GetCustomAttribute<ContextMenuAttribute>();
                if (!hasSlash && !hasComponent && menu == null) continue;

                if (!typeof(Task).IsAssignableFrom(method.ReturnType))
                    throw new InvalidOperationException(
                        $"[INTERACTION] Handler '{method.Name}' in module '{type.Name}' must return Task.");

                // ¦¦ Compile delegate ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
                if (hasComponent && method.GetParameters().Length != 0)
                    throw new InvalidOperationException($"Component handler {method.Name} must be parameterless.");
                if (hasSlash) _ = SlashParameters.Schema(method.GetParameters());

                Func<ModuleBase, object?[], Task> compiledDelegate = CompileMethod(type, method);

                if (menu != null)
                {
                    var parameters = method.GetParameters();
                    var expected = menu.Type == ContextMenuType.User ? typeof(DiscordUser) : typeof(DiscordMessage);
                    if (parameters.Length != 1 || parameters[0].ParameterType != expected)
                        throw new InvalidOperationException($"Menu {menu.Name} requires one {expected.Name} argument.");
                    var entry = new InteractionMetadata(method, type, menu.Name, compiledDelegate, false);
                    if (!_contextMenus.TryAdd(((int)menu.Type, menu.Name), entry))
                        throw new InvalidOperationException($"Duplicate context menu: {menu.Name}");
                }

                // ¦¦ Register component handler ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
                ComponentInteractionAttribute? compAttr =
                    method.GetCustomAttribute<ComponentInteractionAttribute>();

                if (compAttr is not null)
                {
                    bool isWildcard = compAttr.IsWildcard;

                    // Store the routing key without the trailing '*'.
                    string routingKey = isWildcard
                        ? compAttr.CustomId[..^1]   // strip '*'
                        : compAttr.CustomId;

                    var metadata = new InteractionMetadata(
                        method: method,
                        moduleType: type,
                        commandName: compAttr.CustomId,
                        executionBody: compiledDelegate,
                        isWildcard: isWildcard);

                    if (!_componentRegistry.TryAdd(routingKey, metadata))
                        throw new InvalidOperationException($"Duplicate component handler: {routingKey}");

                    if (isWildcard)
                    {
                        lock (_wildcardLock)
                        {
                            if (!_wildcardPrefixes.Contains(routingKey, StringComparer.Ordinal))
                            {
                                _wildcardPrefixes.Add(routingKey);
                                // Keep descending by length so longest prefix wins.
                                _wildcardPrefixes.Sort(static (a, b) => b.Length.CompareTo(a.Length));
                            }
                        }
                    }
                }

                // ¦¦ Register slash command handler ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
                SlashCommandAttribute? slashAttr =
                    method.GetCustomAttribute<SlashCommandAttribute>();

                if (slashAttr is not null)
                {
                    var metadata = new InteractionMetadata(
                        method: method,
                        moduleType: type,
                        commandName: slashAttr.Name,
                        executionBody: compiledDelegate,
                        isWildcard: false);

                    string key = slashAttr.GroupName == null ? slashAttr.Name : $"{slashAttr.GroupName} {slashAttr.Name}";
                    if (!_slashRegistry.TryAdd(key, metadata))
                        throw new InvalidOperationException($"Duplicate slash command: {key}");
                }
            }
        }

        /// <summary>
        /// Registers all interaction modules found in the entry assembly.
        /// Convenience overload of <see cref="RegisterInteractions(Assembly)"/>.
        /// </summary>
        public void RegisterInteractions()
            => RegisterInteractions(Assembly.GetEntryAssembly()
                                    ?? throw new InvalidOperationException(
                                        "Entry assembly could not be determined."));

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Dispatch
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Routes an incoming interaction to the registered handler, runs the full
        /// three-tier precondition pipeline, and invokes the compiled delegate.
        /// </summary>
        /// <param name="context">
        /// The <see cref="CordSharp.Core.Models.CommandContext"/> representing the current interaction.
        /// <c>context.Interaction</c> must be non-null.
        /// </param>
        /// <param name="identifier">
        /// The routing key: the slash command name for type-2 interactions, or the
        /// component custom ID for types 3 and 5.
        /// </param>
        /// <param name="services">
        /// An optional <see cref="IServiceProvider"/> for DI-aware precondition
        /// checks and module instantiation.  Pass <see langword="null"/> for
        /// zero-DI operation.
        /// </param>
        /// <returns>
        /// A <see cref="Task"/> that completes once the handler (or any lifecycle
        /// event) has finished.  This method never throws; all errors are channelled
        /// through <see cref="InteractionErrorAsync"/>.
        /// </returns>
        public async Task ExecuteInteractionAsync(
                    CordSharp.Core.Models.CommandContext context,
                    string identifier,
                    IServiceProvider? services = null)
        {
            // ¦¦ Guards ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            if (context?.Interaction is null || string.IsNullOrWhiteSpace(identifier))
                return;

            int interactionType = context.Interaction.Type;

            // ¦¦ Route resolution ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            var data = context.Interaction.Data;
            var options = data?.Options;
            if (interactionType is 2 or 4 && options?.FirstOrDefault() is { Type: 1 } subcommand)
            {
                identifier = $"{identifier} {subcommand.Name}";
                options = subcommand.Options;
            }
            if (interactionType == 4)
            {
                var focused = options?.FirstOrDefault(option => option.Focused);
                var command = ResolveSlash(identifier);
                bool supported = command?.Parameters.Any(parameter =>
                    string.Equals(parameter.Name, focused?.Name, StringComparison.OrdinalIgnoreCase) &&
                    parameter.IsDefined(typeof(AutocompleteAttribute))) == true;
                var suggestions = supported && focused != null && AutocompleteAsync is { } complete
                    ? await complete(context, identifier, focused).ConfigureAwait(false)
                    : Array.Empty<CommandChoice>();
                await context.Client.SendInteractionResponseAsync(context.Interaction.Id, context.Interaction.Token, 8,
                    new { choices = suggestions.Take(25).ToArray() }).ConfigureAwait(false);
                return;
            }
            InteractionMetadata? metadata = interactionType switch
            {
                2 when data?.CommandType is 2 or 3 => _contextMenus.GetValueOrDefault((data.CommandType, identifier)),
                2 => ResolveSlash(identifier),
                3 or 5 => ResolveComponent(identifier),
                _ => null
            };

            if (metadata is null)
                return;   // No handler registered — silently ignore.

            // ¦¦ DI fallback ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            IServiceProvider effectiveServices = services ?? NullServiceProvider.Instance;

            // ¦¦ Precondition pipeline ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            object?[] arguments;
            try
            {
                if (interactionType == 2 && data?.CommandType is 2 or 3)
                {
                    string collection = data.CommandType == 2 ? "users" : "messages";
                    var target = data.Resolved.GetProperty(collection).GetProperty(data.TargetId!);
                    arguments = new[] { System.Text.Json.JsonSerializer.Deserialize(target, metadata.Parameters[0].ParameterType) };
                }
                else arguments = SlashParameters.Bind(metadata.Parameters, data!, options);
            }
            catch (Exception ex)
            {
                await RaiseEventAsync(InteractionErrorAsync, new InteractionExecutionContext(identifier, interactionType, context, metadata, exception: ex)).ConfigureAwait(false);
                return;
            }

            PreconditionResult pipelineResult = await _pipelineExecutor.ExecuteAsync(
                            context: new CordSharp.Core.Commands.PreconditionContextAdapter(context),
                            services: effectiveServices,
                            command: metadata,
                            moduleType: metadata.ModuleType,
                            commandMethod: metadata.Method,
                            resolvedParameters: metadata.Parameters.Select((parameter, i) => new ResolvedParameter(parameter, arguments[i]))
                        ).ConfigureAwait(false);

            if (!pipelineResult.IsSuccess)
            {
                await RaiseEventAsync(PreconditionFailedAsync, new InteractionExecutionContext(
                    identifier: identifier,
                    interactionType: interactionType,
                    context: context,
                    metadata: metadata,
                    preconditionResult: pipelineResult)).ConfigureAwait(false);
                return;
            }

            // ¦¦ Module instantiation ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            ModuleBase? transientModule = ResolveModule(metadata.ModuleType, effectiveServices);
            if (transientModule is null)
            {
                await RaiseEventAsync(InteractionErrorAsync, new InteractionExecutionContext(
                    identifier: identifier,
                    interactionType: interactionType,
                    context: context,
                    metadata: metadata,
                    exception: new InvalidOperationException(
                        $"[INTERACTION] Failed to instantiate module '{metadata.ModuleType.FullName}'. " +
                         "Ensure the type has a parameterless constructor or is registered in the DI container.")
                )).ConfigureAwait(false);
                return;
            }

            transientModule.Context = context;

            // ¦¦ Invocation ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
            try
            {
                await metadata.Invoke(transientModule, arguments).ConfigureAwait(false);

                await RaiseEventAsync(InteractionExecutedAsync, new InteractionExecutionContext(
                    identifier: identifier,
                    interactionType: interactionType,
                    context: context,
                    metadata: metadata)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await RaiseEventAsync(InteractionErrorAsync, new InteractionExecutionContext(
                    identifier: identifier,
                    interactionType: interactionType,
                    context: context,
                    metadata: metadata,
                    exception: ex)).ConfigureAwait(false);
            }
        }

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Public — Schema export
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Exports a pre-compiled JSON schema array for all registered slash
        /// commands, ready to POST to Discord's bulk overwrite endpoint
        /// (<c>PUT /applications/{id}/commands</c>).
        /// </summary>
        /// <returns>
        /// An array of anonymous schema objects whose shape is determined by
        /// each command's <see cref="SlashCommandAttribute.ToDiscordSchemaPayload"/>
        /// implementation.
        /// </returns>
        public object[] ExportApplicationCommandSchemas()
        {
            var schemas = new List<object>(_slashRegistry.Count);
            var grouped = _slashRegistry.Values.GroupBy(m => m.Method.GetCustomAttribute<SlashCommandAttribute>()!.GroupName);
            foreach (var group in grouped)
            {
                if (group.Key == null)
                {
                    foreach (var command in group)
                    {
                        var attr = command.Method.GetCustomAttribute<SlashCommandAttribute>()!;
                        schemas.Add(new { name = attr.Name, description = attr.Description, type = 1, nsfw = attr.IsNsfw,
                            dm_permission = attr.AllowInDms, default_member_permissions = attr.DefaultMemberPermissions,
                            options = SlashParameters.Schema(command.Parameters) });
                    }
                }
                else
                {
                    if (_slashRegistry.ContainsKey(group.Key)) throw new InvalidOperationException($"Duplicate command group: {group.Key}");
                    var children = group.Select(command =>
                    {
                        var attr = command.Method.GetCustomAttribute<SlashCommandAttribute>()!;
                        return new { type = 1, name = attr.Name, description = attr.Description, options = SlashParameters.Schema(command.Parameters) };
                    }).ToArray();
                    var policies = group.Select(command => command.Method.GetCustomAttribute<SlashCommandAttribute>()!)
                        .Select(attr => (attr.IsNsfw, attr.AllowInDms, attr.DefaultMemberPermissions)).Distinct().ToArray();
                    if (policies.Length != 1) throw new InvalidOperationException($"All subcommands in {group.Key} must share the same command permissions and contexts.");
                    var policy = policies[0];
                    schemas.Add(new { name = group.Key, description = group.Key, type = 1, options = children,
                        nsfw = policy.IsNsfw, dm_permission = policy.AllowInDms, default_member_permissions = policy.DefaultMemberPermissions });
                }
            }
            foreach (var (type, name) in _contextMenus.Keys) schemas.Add(new { name, type });
            return schemas.ToArray();
        }

        /// <summary>
        /// Returns an enumerable snapshot of all registered slash command metadata.
        /// Safe to call concurrently.
        /// </summary>
        public IEnumerable<InteractionMetadata> GetRegisteredSlashCommands()
            => _slashRegistry.Values;

        /// <summary>
        /// Returns an enumerable snapshot of all registered component interaction
        /// metadata (both exact and wildcard).  Safe to call concurrently.
        /// </summary>
        public IEnumerable<InteractionMetadata> GetRegisteredComponents()
            => _componentRegistry.Values;

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Private — Route resolution
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Resolves a slash command metadata entry by name (case-insensitive).
        /// </summary>
        private InteractionMetadata? ResolveSlash(string name)
            => _slashRegistry.TryGetValue(name, out InteractionMetadata? m) ? m : null;

        /// <summary>
        /// Resolves a component handler by custom ID, attempting exact match first
        /// then falling back to longest-prefix wildcard matching.
        /// </summary>
        private InteractionMetadata? ResolveComponent(string customId)
        {
            // O(1) exact match.
            if (_componentRegistry.TryGetValue(customId, out InteractionMetadata? exact))
                return exact;

            // O(n) longest-prefix wildcard scan.  The list is sorted descending by
            // length so the first match is always the most specific.
            lock (_wildcardLock)
            {
                foreach (string prefix in _wildcardPrefixes)
                {
                    if (customId.StartsWith(prefix, StringComparison.Ordinal) &&
                        _componentRegistry.TryGetValue(prefix, out InteractionMetadata? wildcard))
                        return wildcard;
                }
            }

            return null;
        }

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Private — Expression-tree compilation
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Compiles <paramref name="method"/> into a
        /// <c>Func&lt;ModuleBase, Task&gt;</c> delegate via expression trees.
        /// </summary>
        /// <remarks>
        /// Interaction handlers do not accept raw string parameters — Discord
        /// resolves options before delivery — so the signature is always
        /// <c>ModuleBase › Task</c> with no argument array.
        /// </remarks>
        private static Func<ModuleBase, object?[], Task> CompileMethod(Type moduleType, MethodInfo method)
        {
            var module = Expression.Parameter(typeof(ModuleBase));
            var args = Expression.Parameter(typeof(object[]));
            var arguments = method.GetParameters().Select((parameter, index) =>
                Expression.Convert(Expression.ArrayIndex(args, Expression.Constant(index)), parameter.ParameterType));
            var call = Expression.Call(Expression.Convert(module, moduleType), method, arguments);
            return Expression.Lambda<Func<ModuleBase, object?[], Task>>(call, module, args).Compile();
        }

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Private — Module resolution
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Resolves a transient instance of <paramref name="moduleType"/> from the
        /// DI container if possible, falling back to <see cref="System.Activator.CreateInstance(Type)"/>.
        /// </summary>
        private static ModuleBase? ResolveModule(Type moduleType, IServiceProvider services)
        {
            if (services.GetService(moduleType) is ModuleBase diInstance)
                return diInstance;

            return Activator.CreateInstance(moduleType) as ModuleBase;
        }

        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦
        // Private — Event dispatch helper
        // ¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦¦

        /// <summary>
        /// Safely invokes a lifecycle event, swallowing subscriber exceptions to
        /// prevent observer failures from propagating into the dispatch loop.
        /// </summary>
        private static async Task RaiseEventAsync(
            Func<InteractionExecutionContext, Task>? handler,
            InteractionExecutionContext payload)
        {
            if (handler is null) return;
            foreach (Func<InteractionExecutionContext, Task> subscriber in handler.GetInvocationList())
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
        /// provided to <see cref="ExecuteInteractionAsync"/>.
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
