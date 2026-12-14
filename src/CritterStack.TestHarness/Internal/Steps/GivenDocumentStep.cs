// -----------------------------------------------------------------------
// <copyright file="GivenDocumentStep.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;

namespace CritterStack.TestHarness.Internal.Steps;

/// <summary>
/// Stores a document (reference data, or a saga at a given step) for the scenario's tenant in its own
/// <c>SaveChangesAsync</c>.
/// </summary>
/// <typeparam name="TDocument">The document type.</typeparam>
internal sealed class GivenDocumentStep<TDocument> : IStoreStep
    where TDocument : class
{
    private readonly TDocument _document;

    /// <summary>
    /// Initializes a new instance of the <see cref="GivenDocumentStep{TDocument}"/> class.
    /// </summary>
    /// <param name="store">The store to write to.</param>
    /// <param name="document">The document.</param>
    internal GivenDocumentStep(StoreRef store, TDocument document)
    {
        Store = store;
        _document = document;
    }

    /// <inheritdoc/>
    public StoreRef Store { get; }

    /// <inheritdoc/>
    public StepKind Kind => StepKind.Given;

    /// <inheritdoc/>
    public string Describe() => $"GivenDocument<{Failure.TypeName(typeof(TDocument))}>" + (Store.IsMain ? string.Empty : $" in {Store.Name}");

    /// <inheritdoc/>
    [SuppressMessage("Major Code Smell", "S3220:Method calls should not resolve ambiguously to overloads with params", Justification = "Storing one document is what Store(params T[]) is for.")]
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        try
        {
            await using var session = context.OpenSession(Store);
            session.Store<TDocument>(_document);
            await session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw Failure.Create(context.CurrentStepLabel, $"storing the document failed with {ExceptionClassifier.Describe(ex)}", ex);
        }
    }
}
