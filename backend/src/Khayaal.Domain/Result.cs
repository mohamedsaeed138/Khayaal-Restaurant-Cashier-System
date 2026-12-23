namespace Khayaal.Domain;

public enum ErrorKind { Invalid, NotFound, Conflict, Forbidden }

/// <summary>An expected failure. The code is stable and translated by the UI; Data carries details such as missing stock.</summary>
public sealed record Error(string Code, ErrorKind Kind = ErrorKind.Invalid, object? Data = null)
{
    public static Error NotFound(string what) => new($"{what}.not_found", ErrorKind.NotFound);
    public static Error Conflict(string code, object? data = null) => new(code, ErrorKind.Conflict, data);
}

public class Result
{
    protected Result(Error? error) => Error = error;
    public Error? Error { get; }
    public bool Ok => Error is null;
    public static readonly Result Success = new(null);
    public static implicit operator Result(Error error) => new(error);
}

public sealed class Result<T> : Result
{
    private readonly T? _value;
    private Result(T value) : base(null) => _value = value;
    private Result(Error error) : base(error) { }
    public T Value => Ok ? _value! : throw new InvalidOperationException($"No value: {Error!.Code}");
    public static implicit operator Result<T>(T value) => new(value);
    public static implicit operator Result<T>(Error error) => new(error);
}
