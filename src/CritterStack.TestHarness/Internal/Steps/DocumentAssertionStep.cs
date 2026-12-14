// -----------------------------------------------------------------------
// <copyright file="DocumentAssertionStep.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// Loads a document by id for the scenario's tenant, after syncing projections if anything was written, and asserts
/// it exists and matches (<c>ThenDocument</c>) or doesn't exist (<c>ThenNoDocument</c>, for example a completed saga).
/// </summary>
/// <typeparam name="TDocument">The document type.</typeparam>
internal sealed class DocumentAssertionStep<TDocument> : IStoreStep
    where TDocument : class
{
    private readonly object _id;
    private readonly bool _expectDocument;
    private readonly Func<TDocument, bool>? _predicate;

    /// <summary>
    /// Initializes a new instance of the <see cref="DocumentAssertionStep{TDocument}"/> class.
    /// </summary>
    /// <param name="store">The store to read.</param>
    /// <param name="id">The document id.</param>
    /// <param name="expectDocument">True for <c>ThenDocument</c>, false for <c>ThenNoDocument</c>.</param>
    /// <param name="predicate">Optional check, for <c>ThenDocument</c>.</param>
    internal DocumentAssertionStep(StoreRef store, object id, bool expectDocument, Func<TDocument, bool>? predicate)
    {
        ArgumentNullException.ThrowIfNull(id);
        Store = store;
        _id = id;
        _expectDocument = expectDocument;
        _predicate = predicate;
    }

    /// <inheritdoc/>
    public StoreRef Store { get; }

    /// <inheritdoc/>
    public StepKind Kind => StepKind.Then;

    /// <inheritdoc/>
    public string Describe() =>
        $"{(_expectDocument ? "ThenDocument" : "ThenNoDocument")}<{Failure.TypeName(typeof(TDocument))}>({_id})" + (Store.IsMain ? string.Empty : $" in {Store.Name}");

    /// <inheritdoc/>
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        await ProjectionSyncRunner.SyncIfDirtyAsync(context, cancellationToken).ConfigureAwait(false);

        TDocument? document;
        try
        {
            await using var session = context.OpenQuerySession(Store);
            document = await session.LoadAsync<TDocument>(_id, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw Failure.Create(context.CurrentStepLabel, $"loading the document failed with {ExceptionClassifier.Describe(ex)}", ex);
        }

        var name = Failure.TypeName(typeof(TDocument));
        var tenant = context.TenantId is null ? string.Empty : $" for tenant {context.TenantId}";
        if (!_expectDocument)
        {
            if (document is not null)
            {
                throw Failure.Create(
                    context.CurrentStepLabel,
                    $"expected no {name} with id {_id}{tenant}, but there is one.{Environment.NewLine}Actual document:{Environment.NewLine}  {PayloadFormatter.Json(context.StoreFor(Store), document)}");
            }

            return;
        }

        if (document is null)
        {
            throw Failure.Create(context.CurrentStepLabel, $"there is no {name} with id {_id}{tenant}");
        }

        if (_predicate is not null && !Predicates.Evaluate(context, () => _predicate(document)))
        {
            throw Failure.Create(
                context.CurrentStepLabel,
                $"the {name} with id {_id} did not match the predicate.{Environment.NewLine}Actual document:{Environment.NewLine}  {PayloadFormatter.Json(context.StoreFor(Store), document)}");
        }
    }
}
