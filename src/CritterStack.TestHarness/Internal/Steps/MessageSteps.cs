// -----------------------------------------------------------------------
// <copyright file="MessageSteps.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// Builds the steps for messages sent through queues, error policies, scheduled messages and documents (ADR-0021,
/// ADR-0022), so the stages that offer them share one place.
/// </summary>
internal static class MessageSteps
{
    /// <summary>Builds a <c>WhenSent</c> or <c>WhenPublished</c>.</summary>
    /// <param name="message">Builds the message.</param>
    /// <param name="publish">True for <c>WhenPublished</c>.</param>
    /// <returns>The step.</returns>
    internal static IScenarioStep When(Func<object> message, bool publish)
    {
        ArgumentNullException.ThrowIfNull(message);
        return new WhenMessageStep(message, publish);
    }

    /// <summary>Builds a <c>WhenScheduledMessagesPlayed</c>.</summary>
    /// <returns>The step.</returns>
    internal static IScenarioStep WhenScheduledMessagesPlayed() => new WhenScheduledMessagesPlayedStep();

    /// <summary>Builds a <c>ThenNotPublished</c>.</summary>
    /// <typeparam name="TMessage">The message type.</typeparam>
    /// <param name="predicate">Optional filter.</param>
    /// <returns>The step.</returns>
    internal static IScenarioStep NotPublished<TMessage>(Func<TMessage, bool>? predicate) => new NotPublishedAssertionStep<TMessage>(predicate);

    /// <summary>Builds a <c>ThenAttempts</c> or <c>ThenRetried</c>.</summary>
    /// <typeparam name="TMessage">The message type.</typeparam>
    /// <param name="expected">The expected count.</param>
    /// <param name="retries">True for <c>ThenRetried</c>.</param>
    /// <param name="predicate">Optional filter.</param>
    /// <returns>The step.</returns>
    internal static IScenarioStep Attempts<TMessage>(int expected, bool retries, Func<TMessage, bool>? predicate) =>
        new AttemptsAssertionStep<TMessage>(expected, retries, predicate);

    /// <summary>Builds a <c>ThenDeadLettered</c> or <c>ThenNotDeadLettered</c>.</summary>
    /// <typeparam name="TMessage">The message type.</typeparam>
    /// <typeparam name="TException">The exception that must have caused it; <see cref="Exception"/> for any.</typeparam>
    /// <param name="expectDeadLetter">True for <c>ThenDeadLettered</c>.</param>
    /// <param name="predicate">Optional filter.</param>
    /// <returns>The step.</returns>
    [SuppressMessage("Major Code Smell", "S4018:Generic methods should provide type parameters", Justification = "The exception type is chosen by the caller.")]
    internal static IScenarioStep DeadLettered<TMessage, TException>(bool expectDeadLetter, Func<TMessage, bool>? predicate)
        where TException : Exception =>
        new DeadLetterAssertionStep<TMessage, TException>(expectDeadLetter, predicate);

    /// <summary>Builds a <c>ThenScheduled</c>.</summary>
    /// <typeparam name="TMessage">The message type.</typeparam>
    /// <param name="predicate">Optional filter.</param>
    /// <param name="delay">Optional expected delay.</param>
    /// <returns>The step.</returns>
    internal static IScenarioStep Scheduled<TMessage>(Func<TMessage, bool>? predicate, TimeSpan? delay) =>
        new ScheduledAssertionStep<TMessage>(predicate, delay);

    /// <summary>Builds a <c>GivenDocument</c>.</summary>
    /// <typeparam name="TDocument">The document type.</typeparam>
    /// <param name="store">The store.</param>
    /// <param name="document">The document.</param>
    /// <returns>The step.</returns>
    internal static IScenarioStep GivenDocument<TDocument>(StoreRef store, TDocument document)
        where TDocument : class
    {
        ArgumentNullException.ThrowIfNull(document);
        return new GivenDocumentStep<TDocument>(store, document);
    }

    /// <summary>Builds a <c>ThenDocument</c> or <c>ThenNoDocument</c>.</summary>
    /// <typeparam name="TDocument">The document type.</typeparam>
    /// <param name="store">The store.</param>
    /// <param name="id">The document id.</param>
    /// <param name="expectDocument">True for <c>ThenDocument</c>.</param>
    /// <param name="predicate">Optional check.</param>
    /// <returns>The step.</returns>
    internal static IScenarioStep Document<TDocument>(StoreRef store, object id, bool expectDocument, Func<TDocument, bool>? predicate)
        where TDocument : class =>
        new DocumentAssertionStep<TDocument>(store, id, expectDocument, predicate);
}
