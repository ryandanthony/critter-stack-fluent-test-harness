// -----------------------------------------------------------------------
// <copyright file="IGivenStage.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;

namespace CritterStack.TestHarness;

/// <summary>
/// Records the starting state of a scenario. Valid after <see cref="TestHarness.Setup"/> or another Given,
/// and before the first <c>When</c> or <c>WhenQuery</c>.
/// </summary>
public interface IGivenStage
{
    /// <summary>
    /// Writes events to the stream <paramref name="id"/> in its own <c>SaveChangesAsync</c>. The first Given for an
    /// id starts the stream; later Givens for the same id append to it.
    /// </summary>
    /// <param name="id">The stream id.</param>
    /// <param name="events">Builds the events from the stream id. Called when the step runs, not when it is recorded.</param>
    /// <returns>The Given stage.</returns>
    IGivenStage GivenStream(Guid id, Func<Guid, object[]> events);

    /// <summary>
    /// Writes events to the stream <paramref name="id"/>, starting it as an aggregate of type
    /// <typeparamref name="TAggregate"/> if this is the first Given for the id. On later Givens for the same id the
    /// events are appended and <typeparamref name="TAggregate"/> is ignored.
    /// </summary>
    /// <typeparam name="TAggregate">The stream's aggregate type.</typeparam>
    /// <param name="id">The stream id.</param>
    /// <param name="events">Builds the events from the stream id. Called when the step runs, not when it is recorded.</param>
    /// <returns>The Given stage.</returns>
    [SuppressMessage("Major Code Smell", "S4018:Generic methods should provide type parameters", Justification = "The aggregate type is chosen by the caller and has no value to infer it from.")]
    IGivenStage GivenStream<TAggregate>(Guid id, Func<Guid, object[]> events)
        where TAggregate : class;

    /// <summary>
    /// Writes events to the string-keyed stream <paramref name="id"/>, for a store with
    /// <c>StreamIdentity.AsString</c>. Otherwise the same as <see cref="GivenStream(Guid, Func{Guid, object[]})"/>.
    /// </summary>
    /// <param name="id">The stream key.</param>
    /// <param name="events">Builds the events from the stream key. Called when the step runs, not when it is recorded.</param>
    /// <returns>The Given stage.</returns>
    IGivenStage GivenStream(string id, Func<string, object[]> events);

    /// <summary>
    /// Writes events to the string-keyed stream <paramref name="id"/>, starting it as an aggregate of type
    /// <typeparamref name="TAggregate"/> if this is the first Given for the id. Otherwise the same as
    /// <see cref="GivenStream{TAggregate}(Guid, Func{Guid, object[]})"/>.
    /// </summary>
    /// <typeparam name="TAggregate">The stream's aggregate type.</typeparam>
    /// <param name="id">The stream key.</param>
    /// <param name="events">Builds the events from the stream key. Called when the step runs, not when it is recorded.</param>
    /// <returns>The Given stage.</returns>
    [SuppressMessage("Major Code Smell", "S4018:Generic methods should provide type parameters", Justification = "The aggregate type is chosen by the caller and has no value to infer it from.")]
    IGivenStage GivenStream<TAggregate>(string id, Func<string, object[]> events)
        where TAggregate : class;

    /// <summary>
    /// Writes events to the stream named by the strongly typed id <paramref name="id"/>. The harness unwraps the id
    /// to the Guid or string it holds, using Marten's value type rules, and that value must match the store's
    /// <c>StreamIdentity</c>. Otherwise the same as <see cref="GivenStream(Guid, Func{Guid, object[]})"/>.
    /// </summary>
    /// <typeparam name="TId">The id type: a single public, gettable property wrapping a Guid or a string.</typeparam>
    /// <param name="id">The stream id.</param>
    /// <param name="events">Builds the events from the typed id. Called when the step runs, not when it is recorded.</param>
    /// <returns>The Given stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> or <paramref name="events"/> is null.</exception>
    /// <exception cref="ArgumentException"><typeparamref name="TId"/> doesn't wrap a single Guid or string, or the
    /// string it wraps is empty.</exception>
    IGivenStage GivenStream<TId>(TId id, Func<TId, object[]> events);

    /// <summary>
    /// Writes events to the stream named by the strongly typed id <paramref name="id"/>, starting it as an aggregate
    /// of type <typeparamref name="TAggregate"/> if this is the first Given for the id. See
    /// <see cref="GivenStream{TId}(TId, Func{TId, object[]})"/> for how the id is unwrapped.
    /// </summary>
    /// <typeparam name="TAggregate">The stream's aggregate type.</typeparam>
    /// <typeparam name="TId">The id type: a single public, gettable property wrapping a Guid or a string.</typeparam>
    /// <param name="id">The stream id.</param>
    /// <param name="events">Builds the events from the typed id. Called when the step runs, not when it is recorded.</param>
    /// <returns>The Given stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> or <paramref name="events"/> is null.</exception>
    /// <exception cref="ArgumentException"><typeparamref name="TId"/> doesn't wrap a single Guid or string, or the
    /// string it wraps is empty.</exception>
    [SuppressMessage("Major Code Smell", "S4018:Generic methods should provide type parameters", Justification = "The aggregate type is chosen by the caller and has no value to infer it from.")]
    IGivenStage GivenStream<TAggregate, TId>(TId id, Func<TId, object[]> events)
        where TAggregate : class;

    /// <summary>
    /// Stores a document for the scenario's tenant in the current store (see <c>InStore</c>), in its own
    /// <c>SaveChangesAsync</c>: reference data a handler reads, or a saga document at a given step.
    /// </summary>
    /// <typeparam name="TDocument">The document type.</typeparam>
    /// <param name="document">The document. Use a fresh id per test.</param>
    /// <returns>The Given stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    IGivenStage GivenDocument<TDocument>(TDocument document)
        where TDocument : class;

    /// <summary>
    /// Sends a message to the endpoint Wolverine routes it to (<c>SendAsync</c>) under message tracking, after running
    /// projection sync if anything was written since the last sync. The handler runs from its queue, so its full error
    /// policy applies (retries, scheduled retries, dead letters, custom actions). Handler failures are recorded for
    /// <c>ThenAttempts</c>, <c>ThenRetried</c> and <c>ThenDeadLettered</c> instead of failing the scenario, and nothing
    /// is left for <c>ThenThrows</c>. A message with no route fails at once.
    /// </summary>
    /// <param name="message">Builds the message. Called when the step runs.</param>
    /// <returns>The command stage, whose Thens refer to this message.</returns>
    ICommandStage WhenSent(Func<object> message);

    /// <summary>
    /// Publishes a message to every endpoint Wolverine routes it to (<c>PublishAsync</c>) under message tracking.
    /// Otherwise the same as <c>WhenSent</c>.
    /// </summary>
    /// <param name="message">Builds the message. Called when the step runs.</param>
    /// <returns>The command stage, whose Thens refer to this message.</returns>
    ICommandStage WhenPublished(Func<object> message);

    /// <summary>
    /// Invokes a command through Wolverine under message tracking, after running projection sync if anything was
    /// written since the last sync. A handler exception is captured for <c>ThenThrows</c>.
    /// </summary>
    /// <param name="command">Builds the command. Called when the step runs.</param>
    /// <returns>The command stage, whose Thens refer to this command.</returns>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "When is the Given/When/Then vocabulary of the harness, which is a C#-only test library.")]
    ICommandStage When(Func<object> command);

    /// <summary>
    /// Invokes a query through Wolverine, after running projection sync if anything was written since the last sync,
    /// and stores the response. A non-null response that isn't a <typeparamref name="TResponse"/> fails the scenario
    /// at once. A handler exception is captured for <c>ThenThrows</c>.
    /// </summary>
    /// <typeparam name="TResponse">The response type the query handler returns.</typeparam>
    /// <param name="query">Builds the query. Called when the step runs.</param>
    /// <returns>The query stage, whose Thens refer to this query.</returns>
    [SuppressMessage("Major Code Smell", "S4018:Generic methods should provide type parameters", Justification = "The response type is chosen by the caller; the query is untyped by design so it can't be inferred.")]
    IQueryStage<TResponse> WhenQuery<TResponse>(Func<object> query);

    /// <summary>
    /// Sends an HTTP request through the host's Alba pipeline under Wolverine message tracking, after running
    /// projection sync if anything was written since the last sync. The response is kept for <c>ThenStatusCode</c> and
    /// <c>ThenResponse</c>, and the tracked session for <c>ThenPublished</c>. An exception thrown by the endpoint is
    /// captured for <c>ThenThrows</c>. Unless a <c>ThenStatusCode</c> follows, a non-2xx status fails at once.
    /// Requires the host to be an <c>IAlbaHost</c>.
    /// </summary>
    /// <param name="request">Configures the Alba request, for example <c>x =&gt; x.Post.Json(body).ToUrl("/orders")</c>.
    /// Called when the step runs. Assert the status with <c>ThenStatusCode</c>, not Alba's <c>StatusCodeShouldBe</c>.</param>
    /// <returns>The HTTP stage, whose Thens refer to this request.</returns>
    IHttpStage WhenHttp(Action<Alba.Scenario> request);

    /// <summary>
    /// Switches the Marten store that the following stream steps (<c>GivenStream</c>, <c>ThenStream*</c>,
    /// <c>ThenAppended*</c>) use, until the next <c>InStore</c>. A scenario starts on the host's main store, and
    /// <c>InStore&lt;IDocumentStore&gt;()</c> switches back to it. The choice carries across <c>When</c>,
    /// <c>WhenQuery</c> and <c>WhenHttp</c>. Every store a scenario names is synced before each action. Commands and
    /// queries aren't affected: Wolverine's <c>[MartenStore]</c> routing picks a handler's store.
    /// </summary>
    /// <typeparam name="TStore">An ancillary store registered with <c>AddMartenStore&lt;TStore&gt;()</c>, or
    /// <see cref="Marten.IDocumentStore"/> for the main store.</typeparam>
    /// <returns>The Given stage.</returns>
    /// <exception cref="InvalidOperationException"><typeparamref name="TStore"/> isn't registered in the host.</exception>
    [SuppressMessage("Major Code Smell", "S4018:Generic methods should provide type parameters", Justification = "The store is chosen by type; there is no value to infer it from.")]
    IGivenStage InStore<TStore>()
        where TStore : class, Marten.IDocumentStore;
}
