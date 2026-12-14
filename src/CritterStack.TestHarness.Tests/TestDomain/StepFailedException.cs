// -----------------------------------------------------------------------
// <copyright file="StepFailedException.cs" company="Ryan Anthony">
// Copyright (c) Ryan Anthony. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace CritterStack.TestHarness.Tests.TestDomain;

/// <summary>
/// Thrown by the checkout step handlers to provoke their error policies.
/// </summary>
public sealed class StepFailedException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StepFailedException"/> class.
    /// </summary>
    public StepFailedException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StepFailedException"/> class.
    /// </summary>
    /// <param name="message">The message.</param>
    public StepFailedException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StepFailedException"/> class.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The inner exception.</param>
    public StepFailedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
