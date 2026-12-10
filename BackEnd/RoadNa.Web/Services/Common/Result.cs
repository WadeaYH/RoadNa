namespace RoadNa.Web.Services.Common;

/// <summary>
/// What a service returns when something can be refused for a business reason ("that team is busy").
/// The controller shows <see cref="Error"/> to the person; nothing is thrown for an expected refusal.
/// </summary>
public class Result
{
    public bool Succeeded { get; protected init; }
    public string Error { get; protected init; } = "";

    public static Result Ok() => new() { Succeeded = true };
    public static Result Fail(string error) => new() { Succeeded = false, Error = error };
}

/// <summary>A <see cref="Result"/> that also carries a value when it worked.</summary>
public sealed class Result<T> : Result
{
    public T Value { get; private init; } = default!;

    public static Result<T> Ok(T value) => new() { Succeeded = true, Value = value };
    public new static Result<T> Fail(string error) => new() { Succeeded = false, Error = error };
}
