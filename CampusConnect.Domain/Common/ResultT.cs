using System.Diagnostics.CodeAnalysis;

namespace CampusConnect.Domain.Common;

/// <summary>Result carrying a value on success.</summary>
public sealed class Result<T> : Result
{
    private readonly T? _value;

    private Result(bool isSuccess, T? value, Error? error) : base(isSuccess, error)
        => _value = value;

    /// <summary>The success value. Throws when the result is a failure.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("The value of a failed Result cannot be accessed.");

    public bool TryGetValue([NotNullWhen(true)] out T? value)
    {
        value = IsSuccess ? _value : default;
        return IsSuccess;
    }

    public static Result<T> Success(T value) => new(true, value, null);

    /// <summary>
    /// Creates a failed result. Named distinctly from the base Failure overloads
    /// because it is a new member returning Result&lt;T&gt;, not a hiding override.
    /// </summary>
    public static Result<T> Fail(Error error) => new(false, default, error);

    /// <summary>
    /// Failure carrying several rule violations. The full list is preserved so the caller
    /// can show every problem at once; the first error is also exposed as Error.
    /// </summary>
    public static Result<T> Fail(IEnumerable<Error> errors)
    {
        var list = errors.ToArray();
        return list.Length == 0 ? Success(default!) : new Result<T>(false, default, list[0]);
    }

    public static Result<T> Fail(string code, string message) => Fail(Error.Rule(code, message));

    /// <summary>Returns the value on success, otherwise <paramref name="fallback"/>.</summary>
    public T ValueOr(T fallback) => IsSuccess ? _value! : fallback;

    public static implicit operator Result<T>(T value) => Success(value);
}