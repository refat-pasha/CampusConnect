using System.Diagnostics.CodeAnalysis;

namespace CampusConnect.Domain.Common;

/// <summary>
/// Outcome of an operation that can fail for expected reasons (business rules,
/// validation, conflicts). Expected failures are returned, not thrown, so callers
/// are forced by the compiler to handle them.
/// </summary>
public class Result
{
    protected Result(bool isSuccess, Error? error)
    {
        switch (isSuccess)
        {
            case true when error is not null:
                throw new InvalidOperationException("A successful Result cannot carry an error.");
            case false when error is null:
                throw new InvalidOperationException("A failed Result must carry an error.");
        }

        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public Error? Error { get; }

    public static Result Success() => new(true, null);

    public static Result Failure(Error error) => new(false, error);

    public static Result Failure(string code, string message) => Failure(Error.Rule(code, message));

    /// <summary>Failure carrying several rule violations at once.</summary>
    public static Result Failure(IEnumerable<Error> errors)
    {
        var list = errors.ToArray();
        return list.Length == 0
            ? Success()
            : Failure(list[0]);
    }
}