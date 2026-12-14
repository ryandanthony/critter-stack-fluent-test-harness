// -----------------------------------------------------------------------
// <copyright file="IThenStage.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;

namespace CritterStack.TestHarness;

/// <summary>
/// Assertions valid after any <c>When</c> or <c>WhenQuery</c>. Stream assertions here read the whole stream,
/// including events from Givens and earlier commands.
/// </summary>
/// <typeparam name="TSelf">The concrete stage, so chained calls keep the stage-specific methods.</typeparam>
public interface IThenStage<out TSelf> : IScenario
    where TSelf : IThenStage<TSelf>
{
    /// <summary>
    /// Asserts that the whole stream contains at least one <typeparamref name="TEvent"/> matching
    /// <paramref name="predicate"/>.
    /// </summary>
    /// <typeparam name="TEvent">The event type.</typeparam>
    /// <param name="id">The stream id.</param>
    /// <param name="predicate">Optional filter. When null, any event of the type matches.</param>
    /// <returns>The same stage.</returns>
    TSelf ThenStreamHasEvent<TEvent>(Guid id, Func<TEvent, bool>? predicate = null);

    /// <summary>
    /// Asserts that the whole string-keyed stream contains at least one <typeparamref name="TEvent"/> matching
    /// <paramref name="predicate"/>.
    /// </summary>
    /// <typeparam name="TEvent">The event type.</typeparam>
    /// <param name="id">The stream key.</param>
    /// <param name="predicate">Optional filter. When null, any event of the type matches.</param>
    /// <returns>The same stage.</returns>
    TSelf ThenStreamHasEvent<TEvent>(string id, Func<TEvent, bool>? predicate = null);

    /// <summary>
    /// Asserts that the whole stream named by a strongly typed id contains at least one <typeparamref name="TEvent"/>
    /// matching <paramref name="predicate"/>. See <see cref="IGivenStage.GivenStream{TId}(TId, Func{TId, object[]})"/> for how the id is unwrapped.
    /// </summary>
    /// <typeparam name="TEvent">The event type.</typeparam>
    /// <typeparam name="TId">The id type: a single public, gettable property wrapping a Guid or a string.</typeparam>
    /// <param name="id">The stream id.</param>
    /// <param name="predicate">Optional filter. When null, any event of the type matches.</param>
    /// <returns>The same stage.</returns>
    TSelf ThenStreamHasEvent<TEvent, TId>(TId id, Func<TEvent, bool>? predicate = null);

    /// <summary>
    /// Asserts that the whole stream contains no <typeparamref name="TEvent"/> matching <paramref name="predicate"/>.
    /// </summary>
    /// <typeparam name="TEvent">The event type.</typeparam>
    /// <param name="id">The stream id.</param>
    /// <param name="predicate">Optional filter. When null, any event of the type counts.</param>
    /// <returns>The same stage.</returns>
    TSelf ThenStreamHasNoEvent<TEvent>(Guid id, Func<TEvent, bool>? predicate = null);

    /// <summary>
    /// Asserts that the whole string-keyed stream contains no <typeparamref name="TEvent"/> matching
    /// <paramref name="predicate"/>.
    /// </summary>
    /// <typeparam name="TEvent">The event type.</typeparam>
    /// <param name="id">The stream key.</param>
    /// <param name="predicate">Optional filter. When null, any event of the type counts.</param>
    /// <returns>The same stage.</returns>
    TSelf ThenStreamHasNoEvent<TEvent>(string id, Func<TEvent, bool>? predicate = null);

    /// <summary>
    /// Asserts that the whole stream named by a strongly typed id contains no <typeparamref name="TEvent"/> matching
    /// <paramref name="predicate"/>.
    /// </summary>
    /// <typeparam name="TEvent">The event type.</typeparam>
    /// <typeparam name="TId">The id type: a single public, gettable property wrapping a Guid or a string.</typeparam>
    /// <param name="id">The stream id.</param>
    /// <param name="predicate">Optional filter. When null, any event of the type counts.</param>
    /// <returns>The same stage.</returns>
    TSelf ThenStreamHasNoEvent<TEvent, TId>(TId id, Func<TEvent, bool>? predicate = null);

    /// <summary>
    /// Asserts that the whole stream has exactly <paramref name="expected"/> events.
    /// </summary>
    /// <param name="id">The stream id.</param>
    /// <param name="expected">The expected event count. Zero matches a stream that doesn't exist.</param>
    /// <returns>The same stage.</returns>
    TSelf ThenStreamEventCount(Guid id, int expected);

    /// <summary>
    /// Asserts that the whole string-keyed stream has exactly <paramref name="expected"/> events.
    /// </summary>
    /// <param name="id">The stream key.</param>
    /// <param name="expected">The expected event count. Zero matches a stream that doesn't exist.</param>
    /// <returns>The same stage.</returns>
    TSelf ThenStreamEventCount(string id, int expected);

    /// <summary>
    /// Asserts that the whole stream named by a strongly typed id has exactly <paramref name="expected"/> events.
    /// </summary>
    /// <typeparam name="TId">The id type, inferred from <paramref name="id"/>.</typeparam>
    /// <param name="id">The stream id.</param>
    /// <param name="expected">The expected event count. Zero matches a stream that doesn't exist.</param>
    /// <returns>The same stage.</returns>
    TSelf ThenStreamEventCount<TId>(TId id, int expected);

    /// <summary>
    /// Claims the exception thrown by the handler of the most recent <c>When</c> or <c>WhenQuery</c>. Put it first
    /// after the step: any other Then that runs while an exception is unclaimed fails with the exception instead.
    /// </summary>
    /// <typeparam name="TException">The expected exception type, or a base type of it. For a cascaded handler's
    /// <see cref="AggregateException"/>, any inner exception of this type matches.</typeparam>
    /// <param name="predicate">Optional check against the matching exception.</param>
    /// <returns>The same stage.</returns>
    TSelf ThenThrows<TException>(Func<TException, bool>? predicate = null)
        where TException : Exception;

    /// <summary>
    /// Loads the document with id <paramref name="id"/> for the scenario's tenant from the current store, after running
    /// projection sync if anything was written since the last sync, and asserts that it exists and matches
    /// <paramref name="predicate"/>. Use it for saga state and for read models stored as documents.
    /// </summary>
    /// <typeparam name="TDocument">The document type.</typeparam>
    /// <param name="id">The document id, of the type the document's id has (Guid, string, int, long or a typed id).</param>
    /// <param name="predicate">Optional check. When null, the document only has to exist.</param>
    /// <returns>The same stage.</returns>
    TSelf ThenDocument<TDocument>(object id, Func<TDocument, bool>? predicate = null)
        where TDocument : class;

    /// <summary>
    /// Asserts that there is no document with id <paramref name="id"/> for the scenario's tenant in the current store,
    /// after running projection sync if anything was written since the last sync. A completed saga's document is
    /// deleted, so this is how a scenario proves a saga finished.
    /// </summary>
    /// <typeparam name="TDocument">The document type.</typeparam>
    /// <param name="id">The document id.</param>
    /// <returns>The same stage.</returns>
    [SuppressMessage("Major Code Smell", "S4018:Generic methods should provide type parameters", Justification = "The document type is chosen by the caller; the id doesn't name it.")]
    TSelf ThenNoDocument<TDocument>(object id)
        where TDocument : class;

    /// <summary>
    /// Sends another message to its routed endpoint. See <see cref="IGivenStage.WhenSent"/>.
    /// </summary>
    /// <param name="message">Builds the message. Called when the step runs.</param>
    /// <returns>The command stage, whose Thens refer to this message.</returns>
    ICommandStage WhenSent(Func<object> message);

    /// <summary>
    /// Publishes another message to its routed endpoints. See <see cref="IGivenStage.WhenPublished"/>.
    /// </summary>
    /// <param name="message">Builds the message. Called when the step runs.</param>
    /// <returns>The command stage, whose Thens refer to this message.</returns>
    ICommandStage WhenPublished(Func<object> message);

    /// <summary>
    /// Invokes another command. See <see cref="IGivenStage.When"/>.
    /// </summary>
    /// <param name="command">Builds the command. Called when the step runs.</param>
    /// <returns>The command stage, whose Thens refer to this command.</returns>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "When is the Given/When/Then vocabulary of the harness, which is a C#-only test library.")]
    ICommandStage When(Func<object> command);

    /// <summary>
    /// Invokes another query. See <see cref="IGivenStage.WhenQuery{TResponse}"/>.
    /// </summary>
    /// <typeparam name="TResponse">The response type the query handler returns.</typeparam>
    /// <param name="query">Builds the query. Called when the step runs.</param>
    /// <returns>The query stage, whose Thens refer to this query.</returns>
    [SuppressMessage("Major Code Smell", "S4018:Generic methods should provide type parameters", Justification = "The response type is chosen by the caller; the query is untyped by design so it can't be inferred.")]
    IQueryStage<TResponse> WhenQuery<TResponse>(Func<object> query);

    /// <summary>
    /// Sends another HTTP request. See <see cref="IGivenStage.WhenHttp"/>.
    /// </summary>
    /// <param name="request">Configures the Alba request. Called when the step runs.</param>
    /// <returns>The HTTP stage, whose Thens refer to this request.</returns>
    IHttpStage WhenHttp(Action<Alba.Scenario> request);

    /// <summary>
    /// Switches the Marten store that the following stream steps use. See <see cref="IGivenStage.InStore{TStore}"/>.
    /// </summary>
    /// <typeparam name="TStore">An ancillary store registered with <c>AddMartenStore&lt;TStore&gt;()</c>, or
    /// <see cref="Marten.IDocumentStore"/> for the main store.</typeparam>
    /// <returns>The same stage.</returns>
    /// <exception cref="InvalidOperationException"><typeparamref name="TStore"/> isn't registered in the host.</exception>
    [SuppressMessage("Major Code Smell", "S4018:Generic methods should provide type parameters", Justification = "The store is chosen by type; there is no value to infer it from.")]
    TSelf InStore<TStore>()
        where TStore : class, Marten.IDocumentStore;
}
